using System.Text.Json;
using System.ComponentModel.DataAnnotations;
using Konaki.Marketplace.Application;
using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Marketplace.Presentation;

[ApiController, Authorize, Route("api/marketplace/quotations")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class QuotationController(MarketplaceDbContext database) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var account = User.AccountId();
        var now = DateTime.UtcNow;
        var quote = await (from row in database.Quotations
                           join job in database.Jobs on row.JobId equals job.Id
                           join provider in database.Providers on row.ProviderId equals provider.Id
                           where row.Id == id && (job.CustomerId == account || provider.OwnerId == account)
                           select new
                           {
                               row.Id, row.Amount, row.Description, row.Items, row.Version, row.ChangeRequest, row.AcceptedAt,
                               ValidUntil = row.ValidUntil ?? job.Deadline,
                               Status = (row.Status == "Submitted" || row.Status == "Revised" || row.Status == "ChangesRequested")
                                   && (row.ValidUntil ?? job.Deadline) <= now ? "Expired" : row.Status,
                               Provider = provider.Name, Customer = job.CustomerId == account,
                               Open = job.Status == "Open", CanRevise = job.Status == "Open" && job.Deadline > now,
                           }).SingleOrDefaultAsync(ct);
        if (quote is null) return NotFound();
        var history = await database.QuotationVersions.Where(row => row.QuotationId == id)
            .OrderByDescending(row => row.Version).ToArrayAsync(ct);
        return Ok(new { Quote = quote, History = history });
    }

    [HttpPost("{id:guid}/{actionName:regex(^(accept|decline|withdraw|request-changes|revise)$)}")]
    public async Task<IActionResult> Change(Guid id, string actionName, ChangeInput input, CancellationToken ct)
    {
        var account = User.AccountId();
        var party = await (from row in database.Quotations
                           join parent in database.Jobs on row.JobId equals parent.Id
                           join provider in database.Providers on row.ProviderId equals provider.Id
                           where row.Id == id && (parent.CustomerId == account || provider.OwnerId == account)
                           select new { parent.Id, Customer = parent.CustomerId == account }).SingleOrDefaultAsync(ct);
        if (party is null || party.Customer != (actionName is "accept" or "decline" or "request-changes")) return NotFound();

        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var job = (await database.Jobs.FromSqlInterpolated(
            $"SELECT * FROM marketplace.jobs WHERE \"Id\" = {party.Id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if (job is null) return NotFound();
        var quote = await database.Quotations.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (quote is null) return NotFound();
        var now = DateTime.UtcNow;
        if (job.Status != "Open" || quote.Version != input.Version ||
            quote.Status is not ("Submitted" or "Revised" or "ChangesRequested"))
            return Conflict(new { message = "This quotation changed or is no longer open. Refresh to see its current status." });

        switch (actionName)
        {
            case "accept" when quote.Status != "ChangesRequested" && (quote.ValidUntil ?? job.Deadline) > now:
                quote.Status = "Accepted";
                quote.AcceptedAt = now;
                job.Status = "Awarded";
                database.Bookings.Add(new MarketplaceBooking
                {
                    Id = Guid.NewGuid(), JobId = job.Id, ProviderId = quote.ProviderId, QuotationId = quote.Id,
                });
                var bidders = await (from bid in database.Quotations
                                     join bidder in database.Providers on bid.ProviderId equals bidder.Id
                                     where bid.JobId == job.Id && (bid.Id == id || bid.Status == "Submitted"
                                         || bid.Status == "Revised" || bid.Status == "ChangesRequested")
                                     select new { bidder.OwnerId, Selected = bid.Id == id }).ToArrayAsync(ct);
                database.AwardNotices.AddRange(bidders.Select(bidder => new AwardNotice
                {
                    JobId = job.Id, AccountId = bidder.OwnerId, Selected = bidder.Selected, CreatedAt = now, EmailReadyAt = now,
                }));
                await database.Quotations.Where(row => row.JobId == job.Id && row.Id != id &&
                    (row.Status == "Submitted" || row.Status == "Revised" || row.Status == "ChangesRequested"))
                    .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, "Rejected"), ct);
                break;
            case "decline":
                quote.Status = "Rejected";
                break;
            case "withdraw":
                quote.Status = "Withdrawn";
                break;
            case "request-changes" when quote.Status != "ChangesRequested" && (quote.ValidUntil ?? job.Deadline) > now
                && job.Deadline > now:
                if (string.IsNullOrWhiteSpace(input.Note) || MarketplaceCatalogue.ContainsContact(input.Note))
                    return BadRequest(new { message = "Describe the requested changes without including contact details." });
                quote.Status = "ChangesRequested";
                quote.ChangeRequest = input.Note.Trim();
                break;
            case "revise" when job.Deadline > now:
                if (input.Terms is null || !ValidTerms(input.Terms, now)) return BadRequest();
                var provider = await database.Providers.SingleAsync(row => row.Id == quote.ProviderId, ct);
                if (provider.Status != "Published")
                    return Conflict(new { message = "A published provider profile and current quotation access are required to revise." });
                database.QuotationVersions.Add(new QuotationVersion
                {
                    QuotationId = id, Version = quote.Version, Amount = quote.Amount, Description = quote.Description, Items = quote.Items,
                    ValidUntil = quote.ValidUntil ?? job.Deadline, ChangeRequest = quote.ChangeRequest,
                    SubmittedAt = quote.UpdatedAt ?? quote.CreatedAt,
                });
                quote.Version++;
                quote.Amount = input.Terms.Amount;
                quote.Description = input.Terms.Description.Trim();
                quote.ValidUntil = input.Terms.ValidUntil?.UtcDateTime;
                quote.Items = ItemDetails(input.Terms);
                quote.Status = "Revised";
                quote.ChangeRequest = null;
                quote.UpdatedAt = now;
                break;
            default:
                return Conflict(new { message = "This action is unavailable for the current quotation." });
        }
        if (actionName is "revise" or "withdraw")
            database.Notifications.Add(new MarketplaceNotification
            {
                AccountId = job.CustomerId, JobId = job.Id, JobTitle = job.Title,
                Kind = actionName == "revise" ? "QuotationRevised" : "QuotationWithdrawn",
                Href = $"/marketplace/quotations/{quote.Id}",
            });
        await database.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    internal static bool ValidTerms(QuoteInput input, DateTime now) => decimal.Round(input.Amount, 2) == input.Amount
        && (input.ValidUntil is null || (input.ValidUntil.Value.UtcDateTime > now && input.ValidUntil.Value.UtcDateTime <= now.AddYears(1)))
        && !MarketplaceCatalogue.ContainsContact(input.Description)
        && (input.Items is not { Length: > 0 } || (input.Items.All(item => item is not null
            && !string.IsNullOrWhiteSpace(item.Label) && !MarketplaceCatalogue.ContainsContact(item.Label)
            && item.Amount > 0 && decimal.Round(item.Amount, 2) == item.Amount)
            && input.Items.Sum(item => item.Amount) == input.Amount));

    internal static JsonDocument? ItemDetails(QuoteInput input) => input.Items is { Length: > 0 }
        ? JsonSerializer.SerializeToDocument(input.Items, JsonSerializerOptions.Web) : null;

    public sealed record ChangeInput([Range(1, int.MaxValue)] int Version, [StringLength(500)] string? Note, QuoteInput? Terms);
}

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Konaki.Marketplace.Application;
using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Marketplace.Presentation;

[ApiController, Authorize, Route("api/marketplace/service-requests")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ServiceRequestsController(MarketplaceDbContext database, SubscriptionAccess access) : ControllerBase
{
    [HttpPost, EnableRateLimiting("marketplace-service-requests")]
    public async Task<IActionResult> Create(Input input, CancellationToken ct)
    {
        if (input.ProviderId.HasValue == input.ListingId.HasValue)
            return BadRequest(new { message = "Choose one provider or service listing." });

        var account = User.AccountId()!.Value;
        var listing = input.ListingId is { } listingId
            ? await access.ApplyVisibility(database.Offerings).AsNoTracking().SingleOrDefaultAsync(
                item => item.Id == listingId && item.Kind == "listing" && item.Status == "Published"
                    && item.Provider.Status == "Published", ct)
            : null;
        if (input.ListingId.HasValue && listing is null) return NotFound();
        var providerId = listing?.ProviderId ?? input.ProviderId;
        var provider = await database.Providers.AsNoTracking().SingleOrDefaultAsync(
            row => row.Id == providerId && row.Status == "Published", ct);
        if (provider is null) return NotFound();
        if (provider.OwnerId == account)
            return BadRequest(new { message = "Choose a provider other than your own profile." });

        var jobInput = new JobInput(input.Title, input.Description, input.District,
            listing?.Category ?? provider.Category, input.Budget, input.Deadline);
        if (JobsController.Validate(jobInput) is { } error) return BadRequest(new { message = error });
        if (!await access.AllowsCategoryAsync(provider, jobInput.Category, ct))
            return Conflict(new { message = "This provider is currently unavailable for new requests." });

        var job = new CustomerJob
        {
            Id = Guid.NewGuid(), CustomerId = account, TargetProviderId = provider.Id,
            RequestType = input.RequestType, ListingId = listing?.Id, CreatedAt = DateTime.UtcNow, Status = "Open",
        };
        JobsController.Apply(job, jobInput);
        database.Jobs.Add(job);
        await database.SaveChangesAsync(ct);
        return StatusCode(201, new { job.Id });
    }

    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var account = User.AccountId()!.Value;
        var items = Visible(account).OrderByDescending(row => row.CreatedAt).ThenBy(row => row.Id).Take(100);
        return Ok(await Describe(items, account).ToArrayAsync(ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var account = User.AccountId()!.Value;
        var item = await Describe(Visible(account).Where(row => row.Id == id), account).SingleOrDefaultAsync(ct);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost("{id:guid}/cancel")]
    public Task<IActionResult> Cancel(Guid id, CancellationToken ct) => End(id, true, ct);

    [HttpPost("{id:guid}/decline")]
    public Task<IActionResult> Decline(Guid id, CancellationToken ct) => End(id, false, ct);

    private async Task<IActionResult> End(Guid id, bool customer, CancellationToken ct)
    {
        var account = User.AccountId()!.Value;
        var now = DateTime.UtcNow;
        var change = await database.Jobs.Where(row => row.Id == id && row.TargetProviderId != null
            && row.Status == "Open" && row.Deadline > now
            && (customer ? row.CustomerId == account : row.TargetProvider!.OwnerId == account))
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, customer ? "Cancelled" : "Declined"), ct);
        return change == 1 ? NoContent() : NotFound();
    }

    private IQueryable<CustomerJob> Visible(Guid account) => database.Jobs.AsNoTracking()
        .Where(row => row.TargetProviderId != null && (row.CustomerId == account || row.TargetProvider!.OwnerId == account));

    private IQueryable<RequestView> Describe(IQueryable<CustomerJob> jobs, Guid account)
    {
        var now = DateTime.UtcNow;
        return jobs.Select(row => new RequestView(row.Id, row.Title, row.Description, row.District, row.Category, row.Budget,
                row.Deadline, row.CreatedAt, row.RequestType!, row.Status == "Open" && row.Deadline <= now ? "Expired" : row.Status,
                row.CustomerId == account, row.TargetProvider!.Name, row.Listing == null ? null : row.Listing.Title,
                row.TargetProvider.Status == "Published" ? row.TargetProvider.Slug : null,
                row.CustomerId == account && row.TargetProvider.Status == "Published" && row.TargetProvider.PublishPhone
                    ? row.TargetProvider.BusinessPhone : null,
                database.Quotations.Where(quote => quote.JobId == row.Id)
                        .Select(quote => new RequestQuote(quote.Id, quote.Amount, quote.Description, quote.Status)).FirstOrDefault()));
    }

    public sealed record RequestView(Guid Id, string Title, string Description, string District, string Category,
        decimal? Budget, DateTime Deadline, DateTime CreatedAt, string RequestType, string Status, bool Sent,
        string ProviderName, string? ListingTitle, string? ProviderSlug, string? BusinessPhone, RequestQuote? Quote);

    public sealed record RequestQuote(Guid Id, decimal Amount, string Description, string Status);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record Input(Guid? ProviderId, Guid? ListingId,
        [Required, RegularExpression("^(Quotation|Booking|Custom)$")] string RequestType,
        [Required, StringLength(100)] string Title,
        [Required, StringLength(2500)] string Description,
        [Required, StringLength(40)] string District,
        [Range(1, 100000000)] decimal? Budget,
        DateTimeOffset Deadline);
}

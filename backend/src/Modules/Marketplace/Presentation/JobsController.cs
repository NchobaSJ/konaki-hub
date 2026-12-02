using Konaki.Marketplace.Application;
using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Marketplace.Presentation;

[ApiController, Route("api/marketplace")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class JobsController(MarketplaceDbContext database, SubscriptionAccess access, BillingCheckout billing) : ControllerBase
{
    [AllowAnonymous, HttpGet("jobs")]
    public async Task<IActionResult> List(string? district, string? category, int page = 1, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var query = database.Jobs.Where(row => row.TargetProviderId == null && row.Status == "Open" && row.Deadline > now);
        if (!string.IsNullOrWhiteSpace(district)) query = query.Where(row => row.District == district);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(row => row.Category == category);
        return Ok(await query.OrderByDescending(row => row.CreatedAt).ThenBy(row => row.Id)
            .Skip((Math.Clamp(page, 1, 10000) - 1) * 24).Take(24).Select(AnonymousJob.Select).ToArrayAsync(ct));
    }

    [Authorize, HttpGet("jobs/opportunities")]
    public async Task<IActionResult> Opportunities(string? category, string? district, int page = 1, CancellationToken ct = default)
    {
        var provider = await database.Providers.AsNoTracking().SingleOrDefaultAsync(row => row.OwnerId == User.AccountId()
            && row.Status == "Published", ct);
        if (provider is null) return Ok(Array.Empty<AnonymousJob>());
        var now = DateTime.UtcNow;
        var term = await access.Active(provider.Id, now).AsNoTracking().SingleOrDefaultAsync(ct);
        var categories = (term?.Categories ?? []).Append(provider.Category).ToArray();
        var districts = provider.ServiceAreas.Append(provider.District).ToArray();
        var query = database.Jobs.Where(row => row.TargetProviderId == null && row.CustomerId != provider.OwnerId
            && row.Status == "Open" && row.Deadline > now && categories.Contains(row.Category) && districts.Contains(row.District));
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(row => row.Category == category);
        if (!string.IsNullOrWhiteSpace(district)) query = query.Where(row => row.District == district);
        return Ok(await query.OrderByDescending(row => row.CreatedAt).ThenBy(row => row.Id)
            .Skip((Math.Clamp(page, 1, 10000) - 1) * 24).Take(24).Select(AnonymousJob.Select).ToArrayAsync(ct));
    }

    [Authorize, HttpGet("jobs/mine")]
    public async Task<IActionResult> Mine(CancellationToken ct) =>
        Ok(await database.Jobs.Where(row => row.TargetProviderId == null && row.CustomerId == User.AccountId())
            .OrderByDescending(row => row.CreatedAt).Take(100).Select(AnonymousJob.Select).ToArrayAsync(ct));

    [AllowAnonymous, HttpGet("jobs/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var owner = User.AccountId();
        return await database.Jobs.Where(row => row.Id == id && row.TargetProviderId == null &&
                ((row.Status == "Open" && row.Deadline > DateTime.UtcNow) || row.CustomerId == owner))
            .Select(AnonymousJob.Select).SingleOrDefaultAsync(ct) is { } job ? Ok(job) : NotFound();
    }

    [Authorize, HttpPost("jobs")]
    public async Task<IActionResult> Create(JobInput input, CancellationToken ct)
    {
        if (Validate(input) is { } failure) return BadRequest(new { message = failure });
        var job = new CustomerJob { Id = Guid.NewGuid(), CustomerId = User.AccountId()!.Value, CreatedAt = DateTime.UtcNow };
        Apply(job, input);
        database.Jobs.Add(job);
        if (input.Contact is not null)
        {
            var contact = new JobContact { JobId = job.Id };
            input.Contact.Apply(contact);
            database.JobContacts.Add(contact);
        }
        await database.SaveChangesAsync(ct);
        return StatusCode(201, new { job.Id, job.Status });
    }

    [Authorize, HttpDelete("jobs/{id:guid}")]
    public Task<IActionResult> Delete(Guid id, CancellationToken ct) => DeleteJob(id, User.AccountId()!.Value, ct);

    [Authorize(Policy = "marketplace.jobs.moderate"), HttpGet("admin/jobs")]
    public async Task<IActionResult> ModerationQueue(string? search, string? category, int page, CancellationToken ct)
    {
        var query = database.Jobs.AsNoTracking().Where(row => row.TargetProviderId == null
            && (row.Status == "Open" || row.Status == "Closed" || row.Status == "Awarded"
                || database.JobPublishedEvents.Any(item => item.JobId == row.Id)));
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(row => row.Category == category);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(row => row.Title.ToLower().Contains(term) || row.Description.ToLower().Contains(term));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
            .Skip((Math.Clamp(page, 1, 1000000) - 1) * 20).Take(20)
            .Select(AnonymousJob.Select).ToArrayAsync(ct);
        return Ok(new { Items = items, Total = total });
    }

    [Authorize(Policy = "marketplace.jobs.moderate"), HttpDelete("admin/jobs/{id:guid}")]
    public Task<IActionResult> Moderate(Guid id, CancellationToken ct) => DeleteJob(id, null, ct);

    private async Task<IActionResult> DeleteJob(Guid id, Guid? owner, CancellationToken ct)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(ct);
        var eligible = owner is { } account
            ? database.Jobs.FromSqlInterpolated($"""
                SELECT * FROM marketplace.jobs WHERE "Id" = {id} AND "TargetProviderId" IS NULL
                    AND "CustomerId" = {account} FOR UPDATE
                """)
            : database.Jobs.FromSqlInterpolated($"""
                SELECT * FROM marketplace.jobs WHERE "Id" = {id} AND "TargetProviderId" IS NULL
                    AND ("Status" IN ('Open', 'Closed', 'Awarded') OR EXISTS (
                        SELECT 1 FROM marketplace.job_published_outbox WHERE "JobId" = {id}
                    )) FOR UPDATE
                """);
        var job = (await eligible.ToListAsync(ct)).SingleOrDefault();
        if (job is null) return NotFound();

        var bidders = await (from quote in database.Quotations
                             join provider in database.Providers on quote.ProviderId equals provider.Id
                             where quote.JobId == id
                             select provider.OwnerId).Distinct().ToArrayAsync(ct);
        database.Notifications.AddRange(bidders.Select(bidder => new MarketplaceNotification
        {
            AccountId = bidder, Kind = owner.HasValue ? "JobDeleted" : "JobRemovedByModeration", JobTitle = job.Title,
        }));
        if (owner is null)
            database.Notifications.Add(new MarketplaceNotification
            {
                AccountId = job.CustomerId, Kind = "YourJobRemovedByModeration", JobTitle = job.Title,
            });

        await database.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT "Id" FROM marketplace.bookings WHERE "JobId" = {id} FOR UPDATE;

            INSERT INTO marketplace.account_file_cleanup ("ObjectKey")
                SELECT "ObjectKey" FROM marketplace.photos WHERE "JobId" = {id}
                UNION SELECT "ThumbnailKey" FROM marketplace.photos WHERE "JobId" = {id}
                ON CONFLICT DO NOTHING;

            DELETE FROM notifications.marketplace_notices WHERE "JobId" = {id};
            DELETE FROM notifications.booking_reminders WHERE "BookingId" IN
                (SELECT "Id" FROM marketplace.bookings WHERE "JobId" = {id});
            DELETE FROM marketplace.booking_reviews WHERE "BookingId" IN
                (SELECT "Id" FROM marketplace.bookings WHERE "JobId" = {id});
            DELETE FROM marketplace.bookings WHERE "JobId" = {id};
            DELETE FROM notifications.award_notices WHERE "JobId" = {id};
            DELETE FROM marketplace.quotation_versions WHERE "QuotationId" IN
                (SELECT "Id" FROM marketplace.quotations WHERE "JobId" = {id});
            DELETE FROM notifications.job_matches WHERE "JobId" = {id};
            DELETE FROM marketplace.job_published_outbox WHERE "JobId" = {id};
            DELETE FROM marketplace.photos WHERE "JobId" = {id};
            """, ct);
        database.Jobs.Remove(job);
        await database.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    [Authorize, HttpPost("jobs/{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        await using var transaction = await database.Database.BeginTransactionAsync(ct);
        var changed = await database.Jobs.Where(row => row.Id == id && row.TargetProviderId == null && row.CustomerId == User.AccountId()
                && row.Status == "Draft" && row.Deadline > now)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, "Open"), ct);
        if (changed != 1) return NotFound();
        database.JobPublishedEvents.Add(new JobPublishedEvent { JobId = id, ReadyAt = now });
        await database.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    [Authorize, HttpPost("jobs/{id:guid}/close")]
    public Task<IActionResult> Close(Guid id, CancellationToken ct) => End(id, "Closed", ct);

    [Authorize, HttpPost("jobs/{id:guid}/cancel")]
    public Task<IActionResult> Cancel(Guid id, CancellationToken ct) => End(id, "Cancelled", ct);

    private async Task<IActionResult> End(Guid id, string status, CancellationToken ct) =>
        await database.Jobs.Where(row => row.Id == id && row.TargetProviderId == null && row.CustomerId == User.AccountId()
                && (row.Status == "Open" || (status == "Cancelled" && row.Status == "Draft")))
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, status), ct) == 1 ? NoContent() : NotFound();

    [Authorize, HttpPost("jobs/{id:guid}/quotations"), Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("marketplace-bidding")]
    public Task<IActionResult> Quote(Guid id, QuoteInput input, CancellationToken ct) => SubmitQuote(id, input, false, ct);

    [Authorize, HttpPost("service-requests/{id:guid}/quotations")]
    public Task<IActionResult> QuoteRequest(Guid id, QuoteInput input, CancellationToken ct) => SubmitQuote(id, input, true, ct);

    private async Task<IActionResult> SubmitQuote(Guid id, QuoteInput input, bool direct, CancellationToken ct)
    {
        var account = User.AccountId()!.Value;
        await using var transaction = await database.Database.BeginTransactionAsync(ct);
        var job = (await database.Jobs.FromSqlInterpolated(
            $"SELECT * FROM marketplace.jobs WHERE \"Id\" = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if (job is null || direct != job.TargetProviderId.HasValue || job.CustomerId == account || job.Status != "Open" || job.Deadline <= DateTime.UtcNow)
            return NotFound();
        var provider = await database.Providers.SingleOrDefaultAsync(row =>
            row.OwnerId == account && row.Status == "Published", ct);
        if (direct && provider?.Id != job.TargetProviderId) return NotFound();
        if (provider is null) return Forbid();
        provider = await billing.Lock(provider.Id, account, ct);
        if (provider?.Status != "Published") return Forbid();
        var now = DateTime.UtcNow;
        var plan = await access.EffectiveAsync(provider.Id, now, ct);
        var term = await access.Active(provider.Id, now).AsNoTracking().SingleOrDefaultAsync(ct);
        if (!direct && !SubscriptionAccess.Matches(provider, job, term?.Categories ?? []))
            return Conflict(new { message = "This job is outside your selected categories or service districts." });
        var limit = direct ? plan.DirectQuoteLimit : plan.BidLimit;
        var period = SubscriptionAccess.UsagePeriod(provider.UsageAnchor, now);
        if (limit is { } cap && await CountQuotes(database, provider.Id, direct, period.Start, ct) >= cap)
            return StatusCode(403, new { code = "SUBSCRIPTION_UPGRADE_REQUIRED",
                message = cap == 0 ? "Upgrade to Starter to submit competitive bids." : "You have reached your monthly quotation allowance.",
                resetAt = period.End, requiredPlan = plan.Code == "Free" ? "Basic" : "Pro" });
        if (await database.Quotations.AnyAsync(row => row.JobId == id && row.ProviderId == provider.Id, ct))
            return Conflict(new { message = "You already submitted a quotation." });
        if (!QuotationController.ValidTerms(input, DateTime.UtcNow)) return BadRequest();
        var quote = new Quotation
        {
            Id = Guid.NewGuid(), JobId = id, ProviderId = provider.Id, Amount = input.Amount,
            Description = input.Description.Trim(), CreatedAt = DateTime.UtcNow, ValidUntil = input.ValidUntil?.UtcDateTime, Items = QuotationController.ItemDetails(input),
        };
        database.Quotations.Add(quote);
        database.QuotationUsage.Add(new QuotationUsage { QuotationId = quote.Id, ProviderId = provider.Id, Direct = direct, CreatedAt = quote.CreatedAt });
        database.Notifications.Add(new MarketplaceNotification
        {
            AccountId = job.CustomerId, JobId = job.Id, Kind = "QuotationReceived", JobTitle = job.Title,
            Href = $"/marketplace/quotations/{quote.Id}",
        });
        await database.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return StatusCode(201, new { quote.Id, quote.Status });
    }

    [Authorize, HttpGet("jobs/{id:guid}/quotations")]
    public Task<IActionResult> Quotes(Guid id, CancellationToken ct) => ReadQuotes(id, false, ct);

    [Authorize, HttpGet("service-requests/{id:guid}/quotations")]
    public Task<IActionResult> RequestQuotes(Guid id, CancellationToken ct) => ReadQuotes(id, true, ct);

    private async Task<IActionResult> ReadQuotes(Guid id, bool direct, CancellationToken ct)
    {
        if (!await database.Jobs.AnyAsync(row => row.Id == id && row.TargetProviderId.HasValue == direct
            && row.CustomerId == User.AccountId(), ct)) return NotFound();
        return Ok(await (from quote in database.Quotations
            join provider in database.Providers on quote.ProviderId equals provider.Id
            join job in database.Jobs on quote.JobId equals job.Id
            where quote.JobId == id
            orderby quote.Amount, quote.CreatedAt
            select new
            {
                quote.Id, quote.Amount, quote.Description, quote.Status, quote.CreatedAt, quote.Version,
                ValidUntil = quote.ValidUntil ?? job.Deadline, provider.IsVerified,
                ProviderName = provider.Name, ProviderSlug = provider.Status == "Published" ? provider.Slug : null,
                BusinessPhone = provider.Status == "Published" && provider.PublishPhone ? provider.BusinessPhone : null,
            }).ToArrayAsync(ct));
    }

    [Authorize, HttpGet("quotations/mine")]
    public async Task<IActionResult> MyQuotes(CancellationToken ct) =>
        Ok(await (from quote in database.Quotations
                 join provider in database.Providers on quote.ProviderId equals provider.Id
                 join job in database.Jobs on quote.JobId equals job.Id
                 where provider.OwnerId == User.AccountId()
                 orderby quote.CreatedAt descending
                 select new { quote.Id, quote.JobId, job.Title, quote.Amount, quote.Status, quote.CreatedAt })
            .Take(100).ToArrayAsync(ct));

    internal static Task<int> CountQuotes(MarketplaceDbContext database, Guid providerId, bool direct, DateTime start, CancellationToken ct) =>
        database.QuotationUsage.CountAsync(row => row.ProviderId == providerId && row.Direct == direct && row.CreatedAt >= start, ct);

    internal static string? Validate(JobInput input)
    {
        if (!MarketplaceCatalogue.Valid(input.District, input.Category)) return "Choose a supported district and category.";
        if (input.Deadline <= DateTimeOffset.UtcNow || input.Deadline > DateTimeOffset.UtcNow.AddYears(1))
            return "Choose a future deadline within one year.";
        if (MarketplaceCatalogue.ContainsContact(input.Title) || MarketplaceCatalogue.ContainsContact(input.Description))
            return "Remove contact details and links. Describe the work without naming yourself or sharing an exact address.";
        return null;
    }

    internal static void Apply(CustomerJob job, JobInput input)
    {
        job.Title = input.Title.Trim();
        job.Description = input.Description.Trim();
        job.District = input.District;
        job.Category = input.Category;
        job.Budget = input.Budget;
        job.Deadline = input.Deadline.UtcDateTime;
    }
}

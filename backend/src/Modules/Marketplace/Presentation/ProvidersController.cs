using System.Security.Cryptography;
using System.Text;
using Konaki.Marketplace.Application;
using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Marketplace.Presentation;

[ApiController, Route("api/marketplace")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProvidersController(MarketplaceDbContext database, SubscriptionAccess access) : ControllerBase
{
    [AllowAnonymous, HttpGet("categories")]
    public IActionResult Categories() => Ok(MarketplaceCatalogue.Categories.Select(item => new { item.Key, item.Label }));

    [AllowAnonymous, HttpGet("providers")]
    public async Task<IActionResult> List(string? district, string? category, string? search, int page = 1, CancellationToken ct = default)
    {
        var query = database.Providers.Where(row => row.Status == "Published");
        if (!string.IsNullOrWhiteSpace(district)) query = query.Where(row => row.District == district || row.ServiceAreas.Contains(district));
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(row => row.Category == category);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(row => row.Name.ToLower().Contains(term) || row.Headline.ToLower().Contains(term));
        }
        return Ok(await query.OrderBy(row => row.Name).ThenBy(row => row.Id)
            .Skip((Math.Clamp(page, 1, 10000) - 1) * 24).Take(24).Select(PublicProvider.Select).ToArrayAsync(ct));
    }

    [AllowAnonymous, HttpGet("providers/{slug}")]
    public async Task<IActionResult> Profile(string slug, CancellationToken ct) =>
        await database.Providers.Where(row => row.Slug == slug && row.Status == "Published")
            .Select(PublicProvider.Select).SingleOrDefaultAsync(ct) is { } provider ? Ok(provider) : NotFound();

    [Authorize, HttpGet("providers/mine")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var provider = await database.Providers.AsNoTracking().SingleOrDefaultAsync(row => row.OwnerId == User.AccountId(), ct);
        return new JsonResult(provider is null ? null : PrivateView(provider));
    }

    [Authorize, HttpPost("providers")]
    public async Task<IActionResult> Create(ProviderInput input, CancellationToken ct)
    {
        if (!ValidFacebook(input.FacebookUrl)) return BadRequest(new { message = "Enter an HTTPS link to your Facebook page." });
        if (!Valid(input)) return BadRequest(new { message = "Choose valid coverage and a category, and enter a business email and an international phone number." });
        if (await database.Providers.AnyAsync(row => row.OwnerId == User.AccountId(), ct)) return Conflict();
        var id = Guid.NewGuid();
        var provider = new ProviderProfile { Id = id, OwnerId = User.AccountId()!.Value, Slug = id.ToString("N"),
            UsageAnchor = DateTime.UtcNow, TrialEndsAt = DateTime.UtcNow };
        Apply(provider, input);
        database.Providers.Add(provider);
        try { await database.SaveChangesAsync(ct); }
        catch (DbUpdateException error) when (error.InnerException is Npgsql.PostgresException { SqlState: "23505" }) { return Conflict(); }
        return StatusCode(201, PrivateView(provider));
    }

    [Authorize, HttpPatch("providers/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, ProviderInput input, CancellationToken ct)
    {
        if (!ValidFacebook(input.FacebookUrl)) return BadRequest(new { message = "Enter an HTTPS link to your Facebook page." });
        if (!Valid(input)) return BadRequest(new { message = "Check the districts, category, business phone and email." });
        await using var transaction = await database.Database.BeginTransactionAsync(ct);
        var provider = (await database.Providers.FromSqlInterpolated(
            $"SELECT * FROM marketplace.providers WHERE \"Id\" = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if (provider is null || provider.OwnerId != User.AccountId()) return NotFound();
        if (provider.Status == "PendingReview")
            return Conflict(new { message = "Pause the profile to edit it during review." });
        if (provider.Status == "Published" && (provider.Name != input.Name.Trim() || provider.Type != input.Type
            || provider.Headline != input.Headline.Trim() || provider.Description != input.Description.Trim()))
            return Conflict(new { message = "Pause the profile before changing its name, type, headline or description." });
        if (provider.Category != input.Category &&
            (await access.EffectiveAsync(provider.Id, DateTime.UtcNow, ct)).Code != "Free" &&
            !await access.AllowsCategoryAsync(provider, input.Category, ct))
            return Conflict(new { message = "Select the new primary category in your subscription before changing it." });
        if (provider.Name != input.Name.Trim() || provider.Type != input.Type)
        {
            if (await database.Verifications.AnyAsync(row => row.ProviderId == id && row.Status == "Pending", ct))
                return Conflict(new { message = "Wait for the verification decision before changing the provider name or type." });
            provider.IsVerified = false;
        }
        if (provider.Category != input.Category)
        {
            var now = DateTime.UtcNow;
            var term = await access.Entitled(now).SingleOrDefaultAsync(row => row.ProviderId == id, ct);
            if (term is not null)
                term.Categories = term.Categories.Select(key => key == input.Category ? provider.Category : key).Distinct().ToArray();
        }
        Apply(provider, input);
        await database.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(PrivateView(provider));
    }

    [Authorize, HttpPost("providers/{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken ct)
    {
        var owned = database.Providers.Where(row => row.Id == id && row.OwnerId == User.AccountId());
        var changed = await owned.Where(row => (row.Status == "Draft" || row.Status == "ChangesRequested")
                && row.BusinessPhone != null && row.BusinessPhone != "" && row.BusinessEmail != null && row.BusinessEmail != "")
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, "PendingReview"), ct);
        if (changed == 1) return NoContent();

        var profile = await owned.Select(row => new { row.Status, row.BusinessPhone, row.BusinessEmail }).SingleOrDefaultAsync(ct);
        if (profile is null) return NotFound();
        if (profile.Status == "PendingReview") return NoContent();
        if (profile.Status is "Draft" or "ChangesRequested" &&
            (string.IsNullOrWhiteSpace(profile.BusinessPhone) || string.IsNullOrWhiteSpace(profile.BusinessEmail)))
            return BadRequest(new { message = "Enter your business phone and business email, save your profile, then submit it for publication review." });
        return Conflict(new { message = "This profile is no longer a draft. Refresh to see its current status." });
    }

    [Authorize, HttpPost("providers/{id:guid}/pause")]
    public Task<IActionResult> Pause(Guid id, CancellationToken ct) => OwnerTransition(id, "Draft", ["Published", "PendingReview"], ct);

    [Authorize(Policy = "marketplace.providers.review"), HttpGet("providers/review-queue")]
    public async Task<IActionResult> ReviewQueue(CancellationToken ct) =>
        Ok((await database.Providers.Where(row => row.Status == "PendingReview").OrderBy(row => row.Id)
            .Take(100).ToArrayAsync(ct)).Select(PrivateView));

    [Authorize(Policy = "marketplace.providers.review"), HttpGet("providers/reviews")]
    public async Task<IActionResult> Reviews(string? search, string? category, string? filter, int page,
        [FromServices] IAuthorizationService authorization, CancellationToken ct)
    {
        var canReviewPhotos = (await authorization.AuthorizeAsync(User, "marketplace.media.review")).Succeeded;
        var pendingPhotos = database.Photos.Where(row => row.Status == "PendingReview" && row.DeletedAt == null);
        var query = database.Providers.AsNoTracking();
        if (filter == "photos")
        {
            if (!canReviewPhotos) return Forbid();
            query = query.Where(row => pendingPhotos.Any(photo => photo.ProviderId == row.Id));
        }
        else if (filter != "all") query = query.Where(row => row.Status == "PendingReview");
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(row => row.Category == category);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(row => row.Name.ToLower().Contains(term) || row.Headline.ToLower().Contains(term)
                || row.Slug.ToLower().Contains(term));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(row => row.Name).ThenBy(row => row.Id)
            .Skip((Math.Clamp(page, 1, 1000000) - 1) * 20).Take(20)
            .Select(row => new
            {
                row.Id, row.Name, row.Status, row.District, row.Category,
                PendingPhotos = canReviewPhotos ? pendingPhotos.Count(photo => photo.ProviderId == row.Id) : 0,
            }).ToArrayAsync(ct);
        return Ok(new { Items = items, Total = total });
    }

    [Authorize(Policy = "marketplace.providers.review"), HttpGet("providers/{id:guid}/review")]
    public async Task<IActionResult> ReviewProfile(Guid id, CancellationToken ct) =>
        await database.Providers.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct) is { } profile
            ? Ok(PrivateView(profile)) : NotFound();

    [Authorize(Policy = "marketplace.providers.review"), HttpPost("providers/{id:guid}/publish")]
    public Task<IActionResult> Publish(Guid id, CancellationToken ct) => ReviewTransition(id, "Published", ct);

    [Authorize(Policy = "marketplace.providers.review"), HttpPost("providers/{id:guid}/request-changes")]
    public Task<IActionResult> Changes(Guid id, CancellationToken ct) => ReviewTransition(id, "ChangesRequested", ct);

    private async Task<IActionResult> ReviewTransition(Guid id, string next, CancellationToken ct) =>
        await database.Providers.Where(row => row.Id == id && row.Status == "PendingReview"
            && (next != "Published" || (row.BusinessEmail != null && row.BusinessPhone != null)))
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, next), ct) == 1 ? NoContent() : Conflict();

    private async Task<IActionResult> OwnerTransition(Guid id, string next, string[] previous, CancellationToken ct) =>
        await database.Providers.Where(row => row.Id == id && row.OwnerId == User.AccountId() && previous.Contains(row.Status))
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, next), ct) == 1 ? NoContent() : NotFound();

    public sealed record HeartbeatInput(Guid Visitor);

    [AllowAnonymous, EnableRateLimiting("marketplace-presence"), HttpPost("providers/{id:guid}/presence")]
    public async Task<IActionResult> Heartbeat(Guid id, HeartbeatInput input, CancellationToken ct)
    {
        if (input.Visitor == Guid.Empty) return BadRequest();
        var provider = await database.Providers.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == id && row.Status == "Published", ct);
        if (provider is null) return NotFound();
        if (provider.OwnerId == User.AccountId()) return NoContent();

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{id:N}:{input.Visitor:N}")));
        var now = DateTime.UtcNow;
        await database.Database.ExecuteSqlInterpolatedAsync($"""
            WITH seen AS (
                INSERT INTO marketplace.profile_visits ("ProviderId", "VisitorHash", "LastSeen", "LastCountedAt", "Visits")
                VALUES ({id}, {hash}, {now}, {now}, 1)
                ON CONFLICT ("ProviderId", "VisitorHash") DO UPDATE SET
                    "Visits" = marketplace.profile_visits."Visits" +
                        CASE WHEN marketplace.profile_visits."LastSeen" <= {now.AddMinutes(-30)} THEN 1 ELSE 0 END,
                    "LastSeen" = GREATEST(marketplace.profile_visits."LastSeen", EXCLUDED."LastSeen"),
                    "LastCountedAt" = CASE WHEN marketplace.profile_visits."LastSeen" <= {now.AddMinutes(-30)}
                        THEN EXCLUDED."LastCountedAt" ELSE marketplace.profile_visits."LastCountedAt" END
                RETURNING "LastCountedAt"
            )
            INSERT INTO marketplace.daily_profile_views ("ProviderId", "Day", "Views")
            SELECT {id}, {DateOnly.FromDateTime(now)}, 1 FROM seen WHERE "LastCountedAt" = {now}
            ON CONFLICT ("ProviderId", "Day") DO UPDATE SET "Views" = marketplace.daily_profile_views."Views" + 1
            """, ct);
        return NoContent();
    }

    [Authorize, HttpGet("providers/{id:guid}/analytics")]
    public async Task<IActionResult> Analytics(Guid id, CancellationToken ct)
    {
        var provider = await database.Providers.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id && row.OwnerId == User.AccountId(), ct);
        if (provider is null) return NotFound();
        if (!await access.AllowsAnalyticsAsync(id, DateTime.UtcNow, ct)) return Forbid();
        var liveSince = DateTime.UtcNow.AddSeconds(-75);
        var summary = await database.ProfileVisits.Where(row => row.ProviderId == id).GroupBy(row => row.ProviderId)
            .Select(group => new
            {
                Visits = group.Sum(row => (long)row.Visits),
                ViewingNow = group.Count(row => row.LastSeen > liveSince),
            }).SingleOrDefaultAsync(ct);
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-29));
        var recent = await database.DailyViews.Where(row => row.ProviderId == id && row.Day >= start).SumAsync(row => row.Views, ct);
        return Ok(new { ProfileVisits = summary?.Visits ?? 0, Last30Days = recent, ViewingNow = provider.Status == "Published" ? summary?.ViewingNow ?? 0 : 0 });
    }

    private static bool ValidFacebook(string? value) => string.IsNullOrWhiteSpace(value)
        || (Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
            && uri.IdnHost is "facebook.com" or "www.facebook.com" or "m.facebook.com" or "web.facebook.com"
            && uri.UserInfo.Length == 0 && uri.IsDefaultPort && uri.AbsolutePath.Length > 1);

    private static bool Valid(ProviderInput input) => MarketplaceCatalogue.Valid(input.District, input.Category)
        && (input.ServiceAreas?.All(MarketplaceCatalogue.Districts.Contains) ?? true)
        && !MarketplaceCatalogue.ContainsContact(input.Headline)
        && !MarketplaceCatalogue.ContainsContact(input.Description);

    private static object PrivateView(ProviderProfile provider) => new
    {
        provider.Id, provider.Slug, provider.Type, provider.Name, provider.Headline, provider.Description,
        provider.District, provider.Category, provider.ServiceAreas, provider.BusinessPhone, provider.BusinessEmail, provider.PublishPhone, provider.SupportsWhatsApp, provider.FacebookUrl, provider.Status, provider.IsVerified
    };

    private static void Apply(ProviderProfile provider, ProviderInput input)
    {
        provider.Type = input.Type;
        provider.Name = input.Name.Trim();
        provider.Headline = input.Headline.Trim();
        provider.Description = input.Description.Trim();
        provider.District = input.District;
        provider.Category = input.Category;
        provider.ServiceAreas = input.ServiceAreas?.Where(district => district != input.District).Distinct().ToArray() ?? [];
        provider.SupportsWhatsApp = input.SupportsWhatsApp ?? (provider.BusinessPhone == input.BusinessPhone && provider.SupportsWhatsApp);
        if (input.FacebookUrl is not null)
            provider.FacebookUrl = string.IsNullOrWhiteSpace(input.FacebookUrl) ? null : new Uri(input.FacebookUrl.Trim()).AbsoluteUri;
        provider.PublishPhone = input.PublishPhone ?? (provider.BusinessPhone is null || provider.PublishPhone);
        provider.BusinessPhone = input.BusinessPhone;
        provider.BusinessEmail = input.BusinessEmail;
    }
}

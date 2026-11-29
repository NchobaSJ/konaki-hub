using System.ComponentModel.DataAnnotations;
using Konaki.Marketplace.Application;
using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Marketplace.Presentation;

[ApiController, Route("api/marketplace")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OfferingsController(MarketplaceDbContext database, SubscriptionAccess access) : ControllerBase
{
    [AllowAnonymous, HttpGet("listings")]
    public async Task<IActionResult> Listings(string? category, string? district, int page, CancellationToken ct)
    {
        var query = Public().Where(item => item.Kind == "listing");
        if (!string.IsNullOrEmpty(category)) query = query.Where(item => item.Category == category);
        if (!string.IsNullOrEmpty(district)) query = query.Where(item => item.Provider.District == district || item.Provider.ServiceAreas.Contains(district));
        return Ok(await Describe(await query.OrderByDescending(item => item.UpdatedAt).ThenBy(item => item.Id)
            .Skip((Math.Clamp(page, 1, 10000) - 1) * 24).Take(24).ToArrayAsync(ct), ct));
    }

    [AllowAnonymous, HttpGet("listings/{id:guid}")]
    public async Task<IActionResult> Listing(Guid id, CancellationToken ct)
    {
        var rows = await Public().Where(item => item.Id == id && item.Kind == "listing").ToArrayAsync(ct);
        return rows.Length == 0 ? NotFound() : Ok((await Describe(rows, ct))[0]);
    }

    [AllowAnonymous, HttpGet("providers/{id:guid}/offerings")]
    public async Task<IActionResult> ForProvider(Guid id, CancellationToken ct) =>
        Ok(await Describe(await Public().Where(item => item.ProviderId == id)
            .OrderByDescending(item => item.UpdatedAt).Take(100).ToArrayAsync(ct), ct));

    [Authorize, HttpGet("providers/{id:guid}/offerings/manage")]
    public async Task<IActionResult> Manage(Guid id, CancellationToken ct)
    {
        if (!await database.Providers.AnyAsync(row => row.Id == id && row.OwnerId == User.AccountId(), ct))
            return NotFound();
        return Ok(await database.Offerings.Where(row => row.ProviderId == id)
            .OrderByDescending(row => row.UpdatedAt).Take(100)
            .Select(row => new { row.Id, row.Kind, row.Title, row.Description, row.Category, row.Pricing,
                row.Price, row.Delivery, row.Duration, row.PhotoIds, row.Status }).ToArrayAsync(ct));
    }

    [Authorize, HttpPost("providers/{id:guid}/offerings")]
    public Task<IActionResult> Create(Guid id, Input input, CancellationToken ct) => Save(id, null, input, ct);

    [Authorize, HttpPut("providers/{id:guid}/offerings/{entryId:guid}")]
    public Task<IActionResult> Update(Guid id, Guid entryId, Input input, CancellationToken ct) => Save(id, entryId, input, ct);

    private async Task<IActionResult> Save(Guid id, Guid? entryId, Input input, CancellationToken ct)
    {
        if (input.Kind is not ("listing" or "project")
            || MarketplaceCatalogue.ContainsContact(input.Title) || MarketplaceCatalogue.ContainsContact(input.Description))
            return BadRequest(new { message = "Choose a valid content type and keep contact details on your provider profile." });
        if (input.Kind == "listing" &&
            (input.Pricing is not ("Fixed" or "StartingFrom" or "Hourly" or "Daily" or "Quote")
             || (input.Pricing == "Quote") == (input.Price != null)
             || input.Delivery is not ("OnSite" or "Remote" or "Both")
             || !MarketplaceCatalogue.Categories.Any(category => category.Key == input.Category)
             || (input.Price is { } price && decimal.Round(price, 2) != price)))
            return BadRequest(new { message = "Choose a valid category, delivery method and price. Quote-only services have no price." });

        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var provider = await LockProvider(id, ct);
        if (provider is null) return NotFound();
        var photos = (input.PhotoIds ?? []).Distinct().ToArray();
        if (await database.Photos.CountAsync(row => photos.Contains(row.Id) && row.ProviderId == id
                && row.Purpose == "portfolio" && row.Status == "Approved" && row.DeletedAt == null, ct) != photos.Length)
            return BadRequest(new { message = "Choose approved portfolio photos from your own profile." });
        var item = entryId is null ? new ProviderOffering { Id = Guid.NewGuid(), ProviderId = id, Kind = input.Kind }
            : await database.Offerings.SingleOrDefaultAsync(row => row.Id == entryId && row.ProviderId == id, ct);
        if (item is null) return NotFound();
        if (item.Kind != input.Kind || item.Status is "Published" or "Archived")
            return Conflict(new { message = "Pause published content before editing. Archived content cannot be edited." });
        if (entryId is not null && item.Kind == "listing" && item.Category != input.Category
            && !await access.AllowsCategoryAsync(provider, input.Category!, ct))
            return Conflict(new { message = "Select a service category included in your subscription." });
        if (entryId is null)
        {
            if (input.Kind == "project" && await database.Offerings.CountAsync(row => row.ProviderId == id && row.Kind == "project" && row.Status != "Archived", ct) >= 100)
                return Conflict(new { message = "Archive an existing entry before adding more." });
            database.Offerings.Add(item);
        }
        item.Title = input.Title.Trim();
        item.Description = input.Description.Trim();
        item.Category = input.Kind == "listing" ? input.Category! : "";
        item.Pricing = input.Kind == "listing" ? input.Pricing : null;
        item.Price = input.Kind == "listing" ? input.Price : null;
        item.Delivery = input.Kind == "listing" ? input.Delivery : null;
        item.Duration = input.Kind == "listing" ? input.Duration?.Trim() : null;
        item.PhotoIds = photos;
        item.UpdatedAt = DateTime.UtcNow;
        await database.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return entryId is null ? StatusCode(201, new { item.Id }) : NoContent();
    }

    [Authorize, HttpPost("providers/{id:guid}/offerings/{entryId:guid}/{transition}")]
    public async Task<IActionResult> Transition(Guid id, Guid entryId, string transition, CancellationToken ct)
    {
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var provider = await LockProvider(id, ct);
        if (provider is null) return NotFound();
        var item = await database.Offerings.SingleOrDefaultAsync(row => row.Id == entryId && row.ProviderId == id, ct);
        if (item is null) return NotFound();
        switch (transition)
        {
            case "publish" when item.Status is "Draft" or "Paused":
                if (provider.Status != "Published" || (item.Kind == "listing" && !await access.AllowsCategoryAsync(provider, item.Category, ct)))
                    return Conflict(new { message = "Publish your provider profile and select a category allowed by your current access." });
                if (item.Kind == "listing")
                {
                    var plan = await access.EffectiveAsync(provider.Id, DateTime.UtcNow, ct);
                    if (plan.ListingLimit is { } cap && await access.ApplyVisibility(database.Offerings)
                        .CountAsync(row => row.ProviderId == id && row.Kind == "listing" && row.Status == "Published", ct) >= cap)
                        return Conflict(new { message = "Pause a listing or upgrade your subscription before publishing another." });
                }
                item.Status = "Published";
                break;
            case "pause" when item.Status == "Published":
                item.Status = "Paused";
                break;
            case "archive" when item.Status != "Archived":
                item.Status = "Archived";
                break;
            default: return Conflict(new { message = "This status change is not available." });
        }
        item.UpdatedAt = DateTime.UtcNow;
        await database.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private async Task<ProviderProfile?> LockProvider(Guid id, CancellationToken ct)
    {
        var owner = User.AccountId()!.Value;
        return (await database.Providers.FromSqlInterpolated(
            $"SELECT * FROM marketplace.providers WHERE \"Id\" = {id} AND \"OwnerId\" = {owner} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault();
    }

    private IQueryable<ProviderOffering> Public() => access.ApplyVisibility(
        database.Offerings.AsNoTracking().Include(row => row.Provider)
            .Where(row => row.Status == "Published" && row.Provider.Status == "Published"));

    private async Task<object[]> Describe(ProviderOffering[] rows, CancellationToken ct)
    {
        var ids = rows.SelectMany(row => row.PhotoIds).Distinct().ToArray();
        var photos = await access.VisiblePortfolio(database.Photos).Where(row => ids.Contains(row.Id) && row.Status == "Approved"
            && row.DeletedAt == null && row.Purpose == "portfolio")
            .Select(row => new { row.Id, row.ProviderId }).ToDictionaryAsync(row => row.Id, row => row.ProviderId, ct);
        return rows.Select(row => (object)new
        {
            row.Id, row.Kind, row.Title, row.Description, row.Category, row.Pricing, row.Price, row.Delivery, row.Duration,
            PhotoIds = row.PhotoIds.Where(id => photos.TryGetValue(id, out var provider) && provider == row.ProviderId).ToArray(),
            ProviderName = row.Provider.Name, ProviderSlug = row.Provider.Slug, row.Provider.District,
            BusinessPhone = row.Provider.PublishPhone ? row.Provider.BusinessPhone : null,
        }).ToArray();
    }

    public sealed record Input([Required] string Kind, [Required, StringLength(100)] string Title,
        [Required, StringLength(2000)] string Description, [StringLength(40)] string? Category,
        [StringLength(16)] string? Pricing, [Range(1, 100000000)] decimal? Price,
        [StringLength(16)] string? Delivery, [StringLength(80)] string? Duration, [MaxLength(10)] Guid[]? PhotoIds);
}

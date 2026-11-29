using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Konaki.Identity.Infrastructure.Authentication;
using Konaki.Identity.Infrastructure.Persistence;
using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Api;

[ApiController, Authorize(Policy = "marketplace.providers.review"), Route("api/admin/providers")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProviderAdministrationController(MarketplaceDbContext database,
    KonakiIdentityDbContext identity, AccessPermissions permissions, BillingCheckout billing) : ControllerBase
{
    private Guid Actor => Guid.Parse(User.FindFirstValue("sub")!);
    private async Task<bool> IsOwnerAsync() => (await permissions.GetAsync(Actor)).Roles.Contains("SuperAdmin");

    [HttpGet]
    public async Task<IActionResult> List(string? search, int page = 1, CancellationToken ct = default)
    {
        if (!await IsOwnerAsync()) return Forbid();
        var query = database.Providers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(row => row.Name.ToLower().Contains(term)
                || (row.BusinessEmail != null && row.BusinessEmail.ToLower().Contains(term)));
        }

        var count = await query.CountAsync(ct);
        var items = await query.OrderBy(row => row.Name).ThenBy(row => row.Id)
            .Skip((Math.Clamp(page, 1, 100000) - 1) * 20).Take(20)
            .Select(row => new { row.Id, row.Name, row.Status, row.District, row.BusinessPhone, row.BusinessEmail }).ToArrayAsync(ct);
        return Ok(new { Total = count, Items = items });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        if (!await IsOwnerAsync()) return Forbid();
        var profile = await database.Providers.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (profile is null) return NotFound();
        var account = await identity.Users.Where(row => row.Id == profile.OwnerId)
            .Select(row => new { row.FirstName, row.LastName, row.Email, row.Status, row.CreatedAt }).SingleOrDefaultAsync(ct);
        var now = DateTime.UtcNow;
        var terms = await database.SubscriptionTerms.AsNoTracking().Where(row => row.ProviderId == id)
            .OrderByDescending(row => row.StartsAt).ToArrayAsync(ct);
        var invoices = await database.Checkouts.AsNoTracking().Where(row => row.ProviderId == id)
            .OrderByDescending(row => row.CreatedAt).Select(row => new
            {
                row.Id, row.PlanName, row.Amount, row.Currency, row.Operation, row.Method, row.Status, row.CreatedAt, row.SettledAt,
            }).ToArrayAsync(ct);
        var listings = await database.Offerings.Where(row => row.ProviderId == id)
            .Select(row => new { row.Id, row.Kind, row.Title, row.Category, row.Status, row.Price, row.Description }).ToArrayAsync(ct);
        var photos = await database.Photos.Where(row => row.ProviderId == id && row.DeletedAt == null)
            .Select(row => new { row.Id, row.Purpose, row.Status }).ToArrayAsync(ct);
        var verification = await database.Verifications.Where(row => row.ProviderId == id)
            .OrderByDescending(row => row.SubmittedAt).Select(row => new { row.Kind, row.Status, row.Reason, row.SubmittedAt, row.ReviewedAt }).ToArrayAsync(ct);
        var visits = await database.ProfileVisits.Where(row => row.ProviderId == id)
            .GroupBy(row => row.ProviderId).Select(group => new
            {
                ProfileVisits = group.Sum(row => (long)row.Visits),
                ViewingNow = group.Count(row => row.LastSeen > now.AddSeconds(-75)),
            }).SingleOrDefaultAsync(ct);
        return Ok(new
        {
            Profile = profile, Account = account, Active = terms.FirstOrDefault(row => row.StartsAt <= now && row.EndsAt > now),
            Terms = terms, Invoices = invoices, Listings = listings, Photos = photos, Verification = verification, Analytics = visits,
        });
    }

    [HttpPost("{id:guid}/complimentary")]
    public async Task<IActionResult> Grant(Guid id, GrantInput input, CancellationToken ct)
    {
        if (!await IsOwnerAsync()) return Forbid();
        await using var transaction = await database.Database.BeginTransactionAsync(ct);
        var provider = await billing.Lock(id, null, ct);
        if (provider is null) return NotFound();
        var now = DateTime.UtcNow;
        if (await database.SubscriptionTerms.AnyAsync(row => row.ProviderId == id && row.EndsAt > now, ct) ||
            await database.Checkouts.AnyAsync(row => row.ProviderId == id && row.Status == "Pending" && row.ExpiresAt > now, ct))
            return Conflict(new { message = "An active or scheduled term or an open checkout already exists. Resolve it before granting complimentary access." });
        var plan = await database.BillingPlans.SingleOrDefaultAsync(row => row.Code == input.Plan && row.Enabled, ct);
        if (plan is null) return BadRequest();
        var previous = await database.SubscriptionTerms.Where(row => row.ProviderId == id).OrderByDescending(row => row.StartsAt)
            .Select(row => row.Categories).FirstOrDefaultAsync(ct);
        database.SubscriptionTerms.Add(new SubscriptionTerm
        {
            Id = Guid.NewGuid(), ProviderId = id, Plan = plan.Code, CategoryLimit = plan.CategoryLimit,
            Complimentary = true, GrantedBy = Actor, StartsAt = now, EndsAt = now.AddDays(input.Days),
            Categories = (previous ?? []).Where(category => category != provider.Category)
                .Take(plan.CategoryLimit is int cap ? Math.Max(0, cap - 1) : int.MaxValue).ToArray(),
        });
        await database.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/complimentary/{termId:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, Guid termId, CancellationToken ct)
    {
        if (!await IsOwnerAsync()) return Forbid();
        await using var transaction = await database.Database.BeginTransactionAsync(ct);
        if (await billing.Lock(id, null, ct) is null) return NotFound();
        var now = DateTime.UtcNow;
        var actor = Actor;
        var changed = await database.SubscriptionTerms.Where(row => row.Id == termId && row.ProviderId == id
                && row.Complimentary && !row.IsTrial && row.StartsAt <= now && row.EndsAt > now)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.EndsAt, now)
                .SetProperty(row => row.CancelledAt, now).SetProperty(row => row.RevokedBy, actor), ct);
        if (changed != 1) return Conflict(new { message = "This complimentary term is no longer active." });
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    public sealed record GrantInput([Required, RegularExpression("^(Basic|Pro)$")] string Plan, [Range(1, 3650)] int Days);
}

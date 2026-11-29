using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Infrastructure;
using Konaki.Marketplace.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Konaki.Marketplace.Presentation;

[ApiController, Route("api/marketplace/billing"), Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BillingController(MarketplaceDbContext database, BillingCheckout checkout,
    SubscriptionAccess access, IPaymentGateway gateway, IOptions<SubscriptionLifecycleOptions> lifecycle) : ControllerBase
{
    [HttpGet("plans"), AllowAnonymous]
    public async Task<IActionResult> Plans(CancellationToken ct) => Ok(new
    {
        SimulationEnabled = gateway.IsEnabled,
        Plans = await database.BillingPlans.Where(row => row.Enabled).OrderBy(row => row.MonthlyPrice)
            .Select(row => new { row.Code, row.Name, row.MonthlyPrice, row.CategoryLimit, row.ListingLimit, row.PortfolioLimit, row.DirectQuoteLimit, row.BidLimit, row.ContactReveal, row.MatchingEmail, row.ExtraCategories }).ToArrayAsync(ct),
    });

    [HttpGet("providers/{id:guid}")]
    public async Task<IActionResult> History(Guid id, CancellationToken ct)
    {
        var provider = await database.Providers.Where(row => row.Id == id && row.OwnerId == User.AccountId())
            .Select(row => new { row.Category, row.TrialEndsAt, row.TrialUsed, row.UsageAnchor }).SingleOrDefaultAsync(ct);
        if (provider is null) return NotFound();
        var now = DateTime.UtcNow;
        var terms = await database.SubscriptionTerms.Where(row => row.ProviderId == id)
            .OrderByDescending(row => row.StartsAt).Take(30).ToArrayAsync(ct);
        var invoices = await database.Checkouts.Where(row => row.ProviderId == id && row.OwnerId == User.AccountId())
            .OrderByDescending(row => row.CreatedAt).Take(50).ToArrayAsync(ct);
        var active = await access.Entitled(now).AsNoTracking().SingleOrDefaultAsync(row => row.ProviderId == id, ct);
        var plan = await access.EffectiveAsync(id, now, ct);
        var period = SubscriptionAccess.UsagePeriod(provider.UsageAnchor, now);
        var direct = await JobsController.CountQuotes(database, id, true, period.Start, ct);
        var bids = await JobsController.CountQuotes(database, id, false, period.Start, ct);
        var photos = await database.Photos.CountAsync(row => row.ProviderId == id && row.Purpose == "portfolio" && row.DeletedAt == null, ct);
        var listings = await access.ApplyVisibility(database.Offerings)
            .CountAsync(row => row.ProviderId == id && row.Kind == "listing" && row.Status == "Published", ct);
        return Ok(new
        {
            Plan = plan, TrialEligible = !provider.TrialUsed && !terms.Any(term => term.EndsAt > now)
                && !invoices.Any(invoice => invoice.Status == "Pending" && invoice.ExpiresAt > now),
            Usage = new { Direct = direct, Bids = bids, Photos = photos, Listings = listings, ResetAt = period.End,
                Limits = new { Direct = Allowance(direct, plan.DirectQuoteLimit), Bids = Allowance(bids, plan.BidLimit),
                    Photos = Allowance(photos, plan.PortfolioLimit), Listings = Allowance(listings, plan.ListingLimit),
                    Categories = Allowance(1 + (active?.Categories.Length ?? 0), active is null ? plan.CategoryLimit : active.CategoryLimit) } },
            TrialEndsAt = active?.IsTrial == true ? active.EndsAt : (DateTime?)null,
            TrialDaysRemaining = active?.IsTrial == true ? (int)Math.Ceiling((active.EndsAt - now).TotalDays) : (int?)null,
            GraceCategories = active is not null && active.EndsAt <= now ? active.Categories : [],
            GraceEndsAt = active is not null && active.EndsAt <= now
                ? active.EndsAt.AddDays(lifecycle.Value.GraceDays) : (DateTime?)null,
            PrimaryCategory = provider.Category,
            Active = terms.Where(row => row.StartsAt <= now && row.EndsAt > now).Select(TermView).SingleOrDefault(),
            Terms = terms.Select(TermView), Invoices = invoices.Select(View),
        });
    }

    [HttpPost("providers/{id:guid}/checkout")]
    public async Task<IActionResult> Start(Guid id, CheckoutRequest input, CancellationToken ct)
    {
        if (!gateway.IsEnabled) return NotFound();
        if (!Guid.TryParseExact(input.Key, "D", out var key) || key == Guid.Empty
            || input.Method is not ("BankCard" or "MPesa" or "EcoCash")) return BadRequest();
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var provider = await checkout.Lock(id, User.AccountId(), ct);
        if (provider is null) return NotFound();
        var now = DateTime.UtcNow;
        var prior = await database.Checkouts.AsNoTracking().SingleOrDefaultAsync(row => row.ProviderId == id
            && row.IdempotencyKey == key.ToString(), ct);
        if (prior is not null)
            return prior.Plan == input.Plan && prior.Method == input.Method ? Ok(View(prior)) : Conflict();
        var plan = await database.BillingPlans.AsNoTracking().SingleOrDefaultAsync(row => row.Code == input.Plan && row.Enabled, ct);
        if (plan is null || plan.MonthlyPrice <= 0 || plan.MonthlyPrice >= 100000000
            || plan.Code is not ("Basic" or "Pro" or "CategoryAddOn")
            || (plan.CategoryLimit is { } allowed && (allowed < 1 || allowed > MarketplaceCatalogue.Categories.Length))
            || plan.ExtraCategories is < 0 or > 10) return BadRequest();
        await database.Checkouts.Where(row => row.ProviderId == id && row.Status == "Pending" && row.ExpiresAt <= now)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, "Expired")
                .SetProperty(row => row.SettledAt, now), ct);
        if (await database.Checkouts.AnyAsync(row => row.ProviderId == id && row.Status == "Pending", ct))
            return Conflict(new { message = "Finish or cancel the pending checkout first." });
        var current = await access.Active(id, now).AsNoTracking().SingleOrDefaultAsync(ct);
        if (current is { Complimentary: true, IsTrial: false }) return Conflict(new { message = "Complimentary access is active. Checkout becomes available when it ends." });
        if (plan.Code != "CategoryAddOn" && await database.SubscriptionTerms.AnyAsync(row => row.ProviderId == id && row.StartsAt > now, ct))
            return Conflict(new { message = "A future subscription term has already been paid." });
        if (plan.Code == "CategoryAddOn" && (current is null || current.Plan != "Basic" || current.CategoryLimit is null
            || current.CancelledAt is not null || current.AddOnCount >= BillingCheckout.MaxCategoryAddOns
            || current.CategoryLimit >= MarketplaceCatalogue.Categories.Length || plan.ExtraCategories <= 0))
            return Conflict(new { message = "A category add-on requires an active Basic term with capacity for more categories." });
        var previous = current ?? await access.Entitled(now).AsNoTracking().SingleOrDefaultAsync(row => row.ProviderId == id, ct);
        var operation = current?.IsTrial == true ? "Upgrade" : plan.Code == "CategoryAddOn" ? "AddOn" : current is null ? "Start"
            : current.Plan == plan.Code ? "Renewal" : plan.Code == "Pro" ? "Upgrade" : "Downgrade";
        var payment = new SimulatedCheckout
        {
            Id = Guid.NewGuid(), ProviderId = id, OwnerId = provider.OwnerId, IdempotencyKey = key.ToString(),
            Plan = plan.Code, PlanName = plan.Name, Method = input.Method, Amount = plan.MonthlyPrice,
            CategoryLimit = plan.CategoryLimit, ExtraCategories = plan.ExtraCategories, BaseTermId = previous?.Id,
            Operation = operation, CreatedAt = now, ExpiresAt = now.AddMinutes(20),
        };
        database.Checkouts.Add(payment);
        await database.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return StatusCode(201, View(payment));
    }

    [HttpPost("checkout/{id:guid}/simulate")]
    public async Task<IActionResult> Simulate(Guid id, ScenarioRequest input, CancellationToken ct)
    {
        if (!gateway.IsEnabled) return NotFound();
        if (input.Scenario is not ("success" or "failure" or "cancel" or "expire" or "pending" or "delayed")) return BadRequest();
        var payment = await checkout.ResolveAsync(id, User.AccountId(), input.Scenario, ct);
        return payment is null ? NotFound() : Ok(View(payment));
    }

    [HttpPost("providers/{id:guid}/free")]
    public async Task<IActionResult> ActivateFree(Guid id, CancellationToken ct)
    {
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        if (await checkout.Lock(id, User.AccountId(), ct) is null) return NotFound();
        var now = DateTime.UtcNow;
        if (await access.Active(id, now).AnyAsync(ct))
            return Conflict(new { message = "Your current term must end before Free Forever takes effect." });
        if (!await database.SubscriptionMessages.AnyAsync(row => row.ProviderId == id && row.Kind == "FreeActivated", ct))
        {
            database.SubscriptionMessages.Add(new SubscriptionMessage
                { Id = Guid.NewGuid(), ProviderId = id, Kind = "FreeActivated", ReadyAt = now });
            await database.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPost("providers/{id:guid}/trial")]
    public async Task<IActionResult> ActivateTrial(Guid id, CancellationToken ct)
    {
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var provider = await checkout.Lock(id, User.AccountId(), ct);
        if (provider is null) return NotFound();
        var now = DateTime.UtcNow;
        if (provider.TrialUsed || await database.SubscriptionTerms.AnyAsync(row => row.ProviderId == id && row.EndsAt > now, ct)
            || await database.Checkouts.AnyAsync(row => row.ProviderId == id && row.ExpiresAt > now && row.Status == "Pending", ct))
            return Conflict(new { message = "A Pro trial is unavailable for this provider." });
        database.SubscriptionMessages.AddRange(
            new SubscriptionMessage { Id = Guid.NewGuid(), ProviderId = id, Kind = "TrialStarted", ReadyAt = now },
            new SubscriptionMessage { Id = Guid.NewGuid(), ProviderId = id, Kind = "TrialEnding", ReadyAt = now.AddDays(13) },
            new SubscriptionMessage { Id = Guid.NewGuid(), ProviderId = id, Kind = "TrialExpired", ReadyAt = now.AddDays(14) });
        provider.TrialUsed = true;
        provider.TrialEndsAt = now.AddDays(14);
        database.SubscriptionTerms.Add(new SubscriptionTerm
        {
            Id = Guid.NewGuid(), ProviderId = id, Plan = "Pro", StartsAt = now, EndsAt = provider.TrialEndsAt,
            IsTrial = true, Complimentary = true,
        });
        await database.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPut("providers/{id:guid}/categories")]
    public async Task<IActionResult> Categories(Guid id, CategoryRequest input, CancellationToken ct)
    {
        if (input.Categories.Any(key => !MarketplaceCatalogue.Categories.Any(category => category.Key == key)))
            return BadRequest();
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var provider = await checkout.Lock(id, User.AccountId(), ct);
        if (provider is null) return NotFound();
        var term = await access.Active(id, DateTime.UtcNow).SingleOrDefaultAsync(ct);
        if (term is null) return Conflict(new { message = "An active plan is required for additional categories." });
        var keys = input.Categories.Where(key => key != provider.Category).Distinct().ToArray();
        if (term.CategoryLimit is { } limit && keys.Length >= limit)
            return Conflict(new { message = "The category selection exceeds this plan’s allowance." });
        term.Categories = keys;
        await database.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPost("providers/{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        if (await checkout.Lock(id, User.AccountId(), ct) is null) return NotFound();
        var result = await access.Active(id, DateTime.UtcNow).Where(row => !row.Complimentary && row.CancelledAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.CancelledAt, DateTime.UtcNow), ct);
        await tx.CommitAsync(ct);
        return result == 1 ? NoContent() : Conflict();
    }

    private static object Allowance(int used, int? maximum) =>
        new { Used = used, Maximum = maximum, Remaining = maximum is int cap ? Math.Max(0, cap - used) : (int?)null, Unlimited = maximum is null };

    private static object TermView(SubscriptionTerm term) => new
    {
        term.Id, term.Plan, term.StartsAt, term.EndsAt, term.CancelledAt, term.CategoryLimit, term.AddOnCount,
        term.Categories, term.Complimentary, term.IsTrial,
    };

    private static object View(SimulatedCheckout payment) => new
    {
        payment.Id, payment.Plan, payment.PlanName, payment.Amount, payment.Currency, payment.Method,
        payment.Status, payment.Operation, payment.CreatedAt, payment.ExpiresAt, payment.ConfirmAt, payment.SettledAt,
    };

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record CheckoutRequest([Required, StringLength(24)] string Plan,
        [Required, StringLength(12)] string Method, [Required, StringLength(36)] string Key);
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record ScenarioRequest([Required, StringLength(16)] string Scenario);
    public sealed record CategoryRequest([Required, MaxLength(13)] string[] Categories);
}

using Konaki.Marketplace.Domain;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Marketplace.Infrastructure;

public sealed class SubscriptionAccess(MarketplaceDbContext database)
{
    public IQueryable<SubscriptionTerm> Active(Guid providerId, DateTime now) =>
        Entitled(now).Where(row => row.ProviderId == providerId);

    public IQueryable<SubscriptionTerm> Entitled(DateTime now) =>
        database.SubscriptionTerms.Where(row => row.StartsAt <= now && row.EndsAt > now);

    public async Task<BillingPlan> EffectiveAsync(Guid providerId, DateTime now, CancellationToken ct)
    {
        var code = await Active(providerId, now).Select(row => row.Plan).SingleOrDefaultAsync(ct) ?? "Free";
        return await database.BillingPlans.AsNoTracking().SingleAsync(row => row.Code == code, ct);
    }

    public async Task<bool> AllowsAnalyticsAsync(Guid id, DateTime now, CancellationToken ct) =>
        (await EffectiveAsync(id, now, ct)).ProfileAnalytics;

    public async Task<bool> AllowsCategoryAsync(ProviderProfile provider, string category, CancellationToken ct) =>
        category == provider.Category || await Active(provider.Id, DateTime.UtcNow)
            .AnyAsync(term => term.Categories.Contains(category), ct);

    public static bool Matches(ProviderProfile provider, CustomerJob job, string[] categories) =>
        (provider.Category == job.Category || categories.Contains(job.Category))
        && (provider.District == job.District || provider.ServiceAreas.Contains(job.District));

    public static (DateTime Start, DateTime End) UsagePeriod(DateTime anchor, DateTime now)
    {
        var months = Math.Max(0, (now.Year - anchor.Year) * 12 + now.Month - anchor.Month);
        if (months > 0 && anchor.AddMonths(months) > now) months--;
        return (anchor.AddMonths(months), anchor.AddMonths(months + 1));
    }

    public IQueryable<ProviderOffering> ApplyVisibility(IQueryable<ProviderOffering> query)
    {
        var active = Entitled(DateTime.UtcNow);
        return from row in query
               let code = active.Where(term => term.ProviderId == row.ProviderId).Select(term => term.Plan).FirstOrDefault() ?? "Free"
               let limit = database.BillingPlans.Where(plan => plan.Code == code).Select(plan => plan.ListingLimit).FirstOrDefault()
               where row.Kind != "listing" ||
                   ((row.Category == row.Provider.Category || active.Any(term => term.ProviderId == row.ProviderId && term.Categories.Contains(row.Category)))
                   && (limit == null || database.Offerings.Count(other => other.ProviderId == row.ProviderId && other.Kind == "listing"
                       && other.Status == "Published"
                       && (other.Category == row.Provider.Category || active.Any(term => term.ProviderId == row.ProviderId && term.Categories.Contains(other.Category)))
                       && (other.UpdatedAt < row.UpdatedAt || (other.UpdatedAt == row.UpdatedAt && other.Id.CompareTo(row.Id) < 0))) < limit))
               select row;
    }

    public IQueryable<MarketplacePhoto> VisiblePortfolio(IQueryable<MarketplacePhoto> query)
    {
        var active = Entitled(DateTime.UtcNow);
        return from row in query
               let code = active.Where(term => term.ProviderId == row.ProviderId).Select(term => term.Plan).FirstOrDefault() ?? "Free"
               let limit = database.BillingPlans.Where(plan => plan.Code == code).Select(plan => plan.PortfolioLimit).FirstOrDefault()
               where row.Purpose != "portfolio" ||
                   database.Photos.Count(other => other.ProviderId == row.ProviderId && other.Purpose == "portfolio"
                       && other.Status == "Approved" && other.DeletedAt == null
                       && ((other.PortfolioPriority && !row.PortfolioPriority) ||
                           (other.PortfolioPriority == row.PortfolioPriority &&
                               (other.CreatedAt < row.CreatedAt || (other.CreatedAt == row.CreatedAt && other.Id.CompareTo(row.Id) < 0))))) < limit
               select row;
    }
}

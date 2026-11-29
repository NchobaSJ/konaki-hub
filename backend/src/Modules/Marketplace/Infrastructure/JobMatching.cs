using Konaki.Marketplace.Domain;

namespace Konaki.Marketplace.Infrastructure;

public static class JobMatching
{
    public static IQueryable<Candidate> Candidates(MarketplaceDbContext database, CustomerJob job, DateTime now) =>
        from provider in database.Providers
        join term in database.SubscriptionTerms on provider.Id equals term.ProviderId
        join plan in database.BillingPlans on term.Plan equals plan.Code
        where provider.Status == "Published" && provider.OwnerId != job.CustomerId
            && term.StartsAt <= now && term.EndsAt > now && plan.Enabled
            && (provider.Category == job.Category || term.Categories.Contains(job.Category))
            && (provider.District == job.District || provider.ServiceAreas.Contains(job.District))
            && ((provider.MatchingEmail && plan.MatchingEmail) || (provider.MatchingInApp && plan.MatchingInApp))
        select new Candidate { ProviderId = provider.Id, OwnerId = provider.OwnerId, Email = provider.MatchingEmail && plan.MatchingEmail,
            InApp = provider.MatchingInApp && plan.MatchingInApp };

    public static bool IsOpen(CustomerJob job, DateTime now) =>
        job.TargetProviderId == null && job.Status == "Open" && job.Deadline > now;

    public sealed record Candidate
    {
        public Guid ProviderId { get; init; }
        public Guid OwnerId { get; init; }
        public bool Email { get; init; }
        public bool InApp { get; init; }
    }
}

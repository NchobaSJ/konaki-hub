namespace Konaki.Marketplace.Domain;

public sealed class BillingPlan
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal MonthlyPrice { get; set; }
    public int? CategoryLimit { get; set; }
    public int ExtraCategories { get; set; }
    public int? ListingLimit { get; set; }
    public int PortfolioLimit { get; set; }
    public int? DirectQuoteLimit { get; set; }
    public int? BidLimit { get; set; }
    public bool ContactReveal { get; set; }
    public bool ProfileAnalytics { get; set; }
    public bool MatchingEmail { get; set; }
    public bool MatchingInApp { get; set; }
    public bool Enabled { get; set; } = true;
}

public sealed class SubscriptionTerm
{
    public Guid Id { get; set; }
    public Guid ProviderId { get; set; }
    public string Plan { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public bool IsTrial { get; set; }
    public bool Complimentary { get; set; }
    public Guid? GrantedBy { get; set; }
    public Guid? RevokedBy { get; set; }
    public int? CategoryLimit { get; set; }
    public int AddOnCount { get; set; }
    public string[] Categories { get; set; } = [];
}

public sealed class SimulatedCheckout
{
    public Guid Id { get; set; }
    public Guid ProviderId { get; set; }
    public Guid OwnerId { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public string Plan { get; set; } = "";
    public string PlanName { get; set; } = "";
    public string Method { get; set; } = "";
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "LSL";
    public int? CategoryLimit { get; set; }
    public int ExtraCategories { get; set; }
    public Guid? BaseTermId { get; set; }
    public string Operation { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? ConfirmAt { get; set; }
    public DateTime? SettledAt { get; set; }
    public Guid? AppliedTermId { get; set; }
}

public sealed class SubscriptionNotice
{
    public Guid TermId { get; set; }
    public int DaysBeforeEnd { get; set; }
    public DateTime? RetryAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public sealed class QuotationUsage
{
    public Guid QuotationId { get; set; }
    public Guid ProviderId { get; set; }
    public bool Direct { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class SubscriptionMessage
{
    public Guid Id { get; set; }
    public Guid ProviderId { get; set; }
    public string Kind { get; set; } = "";
    public DateTime ReadyAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int Attempts { get; set; }
}

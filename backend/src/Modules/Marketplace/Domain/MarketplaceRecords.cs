using System.Text.Json;

namespace Konaki.Marketplace.Domain;

public sealed class ProviderProfile
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    public string Type { get; set; } = "";
    public string Slug { get; set; } = "";
    public string Name { get; set; } = "";
    public string Headline { get; set; } = "";
    public string Description { get; set; } = "";
    public string District { get; set; } = "";
    public string[] ServiceAreas { get; set; } = [];
    public string Category { get; set; } = "";
    public string? BusinessPhone { get; set; }
    public string? BusinessEmail { get; set; }
    public bool SupportsWhatsApp { get; set; }
    public string? FacebookUrl { get; set; }
    public bool PublishPhone { get; set; }
    public string Status { get; set; } = "Draft";
    public DateTime UsageAnchor { get; set; }
    public bool TrialUsed { get; set; }
    public DateTime TrialEndsAt { get; set; }
    public bool MatchingEmail { get; set; }
    public bool MatchingInApp { get; set; }
    public bool IsVerified { get; set; }
}

public sealed class CustomerJob
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public Guid? TargetProviderId { get; set; }
    public ProviderProfile? TargetProvider { get; set; }
    public Guid? ListingId { get; set; }
    public ProviderOffering? Listing { get; set; }
    public string? RequestType { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public string District { get; set; } = "";
    public decimal? Budget { get; set; }
    public DateTime Deadline { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Status { get; set; } = "Draft";
}

public sealed class Quotation
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public Guid ProviderId { get; set; }
    public decimal Amount { get; set; }
    public JsonDocument? Items { get; set; }
    public string Description { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public int Version { get; set; } = 1;
    public DateTime? AcceptedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? ValidUntil { get; set; }
    public string? ChangeRequest { get; set; }
    public string Status { get; set; } = "Submitted";
}

public sealed class QuotationVersion
{
    public Guid QuotationId { get; set; }
    public int Version { get; set; }
    public decimal Amount { get; set; }
    public JsonDocument? Items { get; set; }
    public string Description { get; set; } = "";
    public DateTime? ValidUntil { get; set; }
    public DateTime SubmittedAt { get; set; }
    public string? ChangeRequest { get; set; }
}

public sealed class ProfileVisit
{
    public Guid ProviderId { get; set; }
    public string VisitorHash { get; set; } = "";
    public DateTime LastSeen { get; set; }
    public DateTime? LastCountedAt { get; set; }
    public int Visits { get; set; }
}

public sealed class MarketplacePhoto
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    public Guid? ProviderId { get; set; }
    public Guid? JobId { get; set; }
    public string Purpose { get; set; } = "";
    public string OriginalName { get; set; } = "";
    public bool PortfolioPriority { get; set; }
    public string ObjectKey { get; set; } = "";
    public string ThumbnailKey { get; set; } = "";
    public string ContentType { get; set; } = "image/webp";
    public long Bytes { get; set; }
    public string Checksum { get; set; } = "";
    public string Status { get; set; } = "PendingReview";
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
}

public sealed class ProviderVerification
{
    public Guid Id { get; set; }
    public Guid ProviderId { get; set; }
    public Guid OwnerId { get; set; }
    public string Kind { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public DateTime SubmittedAt { get; set; }
    public Guid? ReviewerId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? Reason { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime? EmailSentAt { get; set; }
    public DateTime? RetryEmailAt { get; set; }
}

public sealed class ProviderOffering
{
    public Guid Id { get; set; }
    public Guid ProviderId { get; set; }
    public ProviderProfile Provider { get; set; } = null!;
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public string? Pricing { get; set; }
    public decimal? Price { get; set; }
    public string? Delivery { get; set; }
    public string? Duration { get; set; }
    public Guid[] PhotoIds { get; set; } = [];
    public string Status { get; set; } = "Draft";
    public DateTime UpdatedAt { get; set; }
}


public sealed class DailyProfileViews
{
    public Guid ProviderId { get; set; }
    public DateOnly Day { get; set; }
    public long Views { get; set; }
}

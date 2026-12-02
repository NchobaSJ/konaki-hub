namespace Konaki.Marketplace.Domain;

public sealed class MarketplaceNotification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AccountId { get; set; }
    public Guid? JobId { get; set; }
    public required string Kind { get; set; }
    public required string JobTitle { get; set; }
    public string? Href { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
}

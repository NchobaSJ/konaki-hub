namespace Konaki.Marketplace.Domain;

public sealed class JobPublishedEvent
{
    public Guid JobId { get; set; }
    public CustomerJob Job { get; set; } = null!;
    public Guid Cursor { get; set; }
    public DateTime ReadyAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public int Attempts { get; set; }
    public bool Failed { get; set; }
}

public sealed class JobMatch
{
    public Guid JobId { get; set; }
    public CustomerJob Job { get; set; } = null!;
    public Guid ProviderId { get; set; }
    public ProviderProfile Provider { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public bool InApp { get; set; }
    public DateTime? ReadAt { get; set; }
    public string EmailStatus { get; set; } = "Disabled";
    public DateTime EmailReadyAt { get; set; }
    public int EmailAttempts { get; set; }
    public DateTime? EmailSentAt { get; set; }
}

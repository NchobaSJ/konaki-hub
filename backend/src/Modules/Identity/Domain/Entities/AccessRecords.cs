namespace Konaki.Identity.Domain.Entities;

public sealed class AccessSession
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string DeviceName { get; set; } = "Browser";
    public string SecurityStamp { get; set; } = "";
    public string Workspace { get; set; } = "personal";
    public DateTime CreatedAt { get; set; }
    public DateTime LastUsedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? RevocationReason { get; set; }
}

public sealed class RefreshCredential
{
    public Guid Id { get; set; }
    public Guid SessionId { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? ConsumedAt { get; set; }
    public Guid? ReplacedByTokenId { get; set; }
}

public sealed class SecurityEvent
{
    public long Id { get; set; }
    public Guid? UserId { get; set; }
    public Guid? SessionId { get; set; }
    public string EventType { get; set; } = "";
    public string Outcome { get; set; } = "";
    public Guid? TargetId { get; set; }
    public DateTime CreatedAt { get; set; }
}

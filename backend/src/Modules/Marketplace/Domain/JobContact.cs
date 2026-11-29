namespace Konaki.Marketplace.Domain;

public sealed class JobContact
{
    public Guid JobId { get; set; }
    public string? Phone { get; set; }
    public string? WhatsApp { get; set; }
    public string? Email { get; set; }
    public bool SharePhotos { get; set; }
}

public sealed class ContactReveal
{
    public Guid JobId { get; set; }
    public Guid ProviderId { get; set; }
    public DateTime RevealedAt { get; set; }
    public Guid? SessionId { get; set; }
    public bool Blocked { get; set; }
    public string Methods { get; set; } = "";
}

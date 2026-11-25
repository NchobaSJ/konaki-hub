
namespace Konaki.Infrastructure.Email;

public sealed class EmailSettings
{
    public const string SectionName = "Email";

    public string SmtpHost { get; set; } = string.Empty;

    public int SmtpPort { get; set; } = 1025;

    public string SmtpUsername { get; set; } = string.Empty;

    public string SmtpPassword { get; set; } = string.Empty;

    public bool UseTls { get; set; }

    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "Konaki";
}

using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using System.Text;
using System.Text.RegularExpressions;
using Konaki.Marketplace.Domain;

namespace Konaki.Marketplace.Application;

public sealed record ProviderInput(
    [Required, RegularExpression("^(Individual|Business)$")] string Type,
    [Required, StringLength(100)] string Name,
    [Required, StringLength(120)] string Headline,
    [Required, StringLength(2000)] string Description,
    [Required, StringLength(40)] string District,
    [Required, StringLength(40)] string Category,
    [MaxLength(10)] string[]? ServiceAreas,
    [Required, RegularExpression(@"^\+[1-9][0-9]{6,14}$")] string BusinessPhone,
    [Required, StringLength(254), EmailAddress] string BusinessEmail,
    bool? SupportsWhatsApp = null, [StringLength(500)] string? FacebookUrl = null, bool? PublishPhone = null);

public sealed record JobInput(
    [Required, StringLength(100)] string Title,
    [Required, StringLength(2500)] string Description,
    [Required, StringLength(40)] string District,
    [Required, StringLength(40)] string Category,
    [Range(1, 100000000)] decimal? Budget,
    DateTimeOffset Deadline, JobContactInput? Contact = null);

public sealed record JobContactInput(
    [RegularExpression(@"^\+[1-9][0-9]{6,14}$")] string? Phone,
    [RegularExpression(@"^\+[1-9][0-9]{6,14}$")] string? WhatsApp,
    [EmailAddress, StringLength(254)] string? Email, bool? SharePhotos = null)
{
    public void Apply(JobContact target)
    {
        target.Phone = string.IsNullOrWhiteSpace(Phone) ? null : Phone;
        target.WhatsApp = string.IsNullOrWhiteSpace(WhatsApp) ? null : WhatsApp;
        target.Email = string.IsNullOrWhiteSpace(Email) ? null : Email;
        if (SharePhotos.HasValue) target.SharePhotos = SharePhotos.Value;
    }
}

public sealed record QuoteInput(
    [Range(1, 100000000)] decimal Amount,
    [Required, StringLength(1500)] string Description, DateTimeOffset? ValidUntil = null, [MaxLength(20)] QuoteItem[]? Items = null);

public sealed record QuoteItem([Required, StringLength(100)] string Label, [Range(1, 100000000)] decimal Amount);

public interface IProviderAccountDates
{
    Task<DateTime> CreatedAsync(Guid accountId, CancellationToken ct);
}

public sealed record PublicProvider(Guid Id, string Slug, string Type, string Name, string Headline,
    string Description, string District, string Category, string[] ServiceAreas, string? BusinessPhone, string? BusinessEmail, bool SupportsWhatsApp, string? FacebookUrl, bool IsVerified)
{
    internal static readonly Expression<Func<ProviderProfile, PublicProvider>> Select = row =>
        new(row.Id, row.Slug, row.Type, row.Name, row.Headline, row.Description, row.District,
            row.Category, row.ServiceAreas, row.PublishPhone ? row.BusinessPhone : null, row.BusinessEmail, row.PublishPhone && row.SupportsWhatsApp, row.FacebookUrl, row.IsVerified);
}

public sealed record AnonymousJob(Guid Id, string Title, string Description, string District,
    string Category, decimal? Budget, DateTime Deadline, string Status, string PostedBy)
{
    internal static readonly Expression<Func<CustomerJob, AnonymousJob>> Select = row =>
        new(row.Id, row.Title, row.Description, row.District, row.Category, row.Budget,
            row.Deadline, row.Status, "Konaki customer");
}

public static partial class MarketplaceCatalogue
{
    public static readonly string[] Districts = ["Berea", "Butha-Buthe", "Leribe", "Mafeteng", "Maseru",
        "Mohale’s Hoek", "Mokhotlong", "Qacha’s Nek", "Quthing", "Thaba-Tseka"];
    public static readonly (string Key, string Label)[] Categories =
    [
        ("home", "Home & Property"), ("technology", "IT & Technology"), ("creative", "Creative & Design"),
        ("transport", "Transport & Cabs"), ("cleaning", "Cleaning & Maintenance"), ("photo", "Events & Photography"),
        ("professional", "Professional Services"), ("errands", "Shopping & Errands"),
        ("automotive", "Automotive Services"), ("beauty", "Beauty & Personal Care"),
        ("food", "Food"), ("building", "Building and Renovation"), ("education", "Tutoring and Education"),
    ];
    public static bool Valid(string district, string category) =>
        Districts.Contains(district) && Categories.Any(item => item.Key == category);

    [GeneratedRegex(@"@|\b(?:https?\s*:|www\s*\.|tel\s*:|wa\.me\b|whatsapp\b|phone number\b|email address\b)|\b\d{1,6}\s+(?:[\p{L}]+\s+){1,4}(?:street|road|avenue|lane|drive|close|crescent)\b|(?<!\d)(?:\+?\p{Nd}[\s().\-]*){7,}\p{Nd}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ContactPattern();

    public static bool ContainsContact(string text)
    {
        var normalized = string.Concat(text.Normalize(NormalizationForm.FormKC)
            .Where(character => char.GetUnicodeCategory(character) != System.Globalization.UnicodeCategory.Format));
        return ContactPattern().IsMatch(normalized);
    }
}

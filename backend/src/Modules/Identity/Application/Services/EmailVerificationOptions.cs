using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Konaki.Identity.Application.Services;

public sealed class EmailVerificationOptions
{
    public const string Section = "Identity";
    public double EmailVerificationExpiryHours { get; set; } = 24;
}

public sealed class VerificationLinkOptions
{
    public string FrontendBaseUrl { get; set; } = string.Empty;
}

public sealed class EmailVerificationTokenOptions : DataProtectionTokenProviderOptions
{
    public const string Provider = "KonakiEmailVerification";

    public EmailVerificationTokenOptions() => Name = Provider;
}

public sealed class EmailVerificationTokenProvider(
    IDataProtectionProvider protection,
    IOptions<EmailVerificationTokenOptions> options,
    ILogger<DataProtectorTokenProvider<Domain.Entities.ApplicationUser>> logger)
    : DataProtectorTokenProvider<Domain.Entities.ApplicationUser>(protection, options, logger);


using Konaki.Infrastructure.Email;
using Konaki.Shared.Abstractions.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MimeKit;

namespace Konaki.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<EmailSettings>()
            .Bind(configuration.GetSection(
                EmailSettings.SectionName
            ))
            .Validate(
                settings => !string.IsNullOrWhiteSpace(
                    settings.SmtpHost
                ),
                "SMTP host is required."
            )
            .Validate(
                settings => settings.SmtpPort is > 0 and <= 65535,
                "SMTP port is invalid."
            )
            .Validate(
                settings => MailboxAddress.TryParse(settings.FromAddress, out var mailbox)
                    && mailbox.Address == settings.FromAddress,
                "Email sender address is required."
            )
            .Validate(
                settings => !string.IsNullOrWhiteSpace(
                    settings.FromName
                ),
                "Email sender name is required."
            )
            .Validate(settings => environment.IsDevelopment() || settings.UseTls,
                "SMTP STARTTLS is required outside development.")
            .Validate(settings => string.IsNullOrWhiteSpace(settings.SmtpUsername)
                == string.IsNullOrWhiteSpace(settings.SmtpPassword),
                "SMTP username and password must both be configured or both be empty.")
            .ValidateOnStart();

        services.AddScoped<IEmailService, SmtpEmailService>();

        return services;
    }
}

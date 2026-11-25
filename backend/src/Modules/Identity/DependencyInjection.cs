
using Konaki.Identity.Application.Interfaces;
using Konaki.Identity.Application.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Konaki.Identity.Domain.Entities;
using Konaki.Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Konaki.Identity.Infrastructure.Authentication;

namespace Konaki.Identity;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services,
        IConfiguration configuration, IHostEnvironment environment)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Database connection string is missing.");

        var protection = services.AddDataProtection().SetApplicationName("Konaki");
        if (configuration["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
            protection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

        services.AddOptions<EmailVerificationOptions>()
            .Bind(configuration.GetSection(EmailVerificationOptions.Section))
            .Validate(options => options.EmailVerificationExpiryHours is > 0 and <= 168,
                "Email verification expiry must be greater than zero and at most 168 hours.")
            .ValidateOnStart();
        services.AddOptions<EmailVerificationTokenOptions>()
            .Configure<IOptions<EmailVerificationOptions>>((token, identity) =>
                token.TokenLifespan = TimeSpan.FromHours(identity.Value.EmailVerificationExpiryHours));
        services.AddOptions<VerificationLinkOptions>()
            .Bind(configuration.GetSection("Application"))
            .Validate(options => Uri.TryCreate(options.FrontendBaseUrl, UriKind.Absolute, out var url)
                && (url.Scheme == Uri.UriSchemeHttps || (environment.IsDevelopment() && url.Scheme == Uri.UriSchemeHttp && url.IsLoopback))
                && url.UserInfo.Length == 0 && url.Query.Length == 0 && url.Fragment.Length == 0,
                "The frontend base URL must be HTTPS, or a loopback HTTP URL in development.")
            .ValidateOnStart();
        services.AddSingleton<VerificationResendLimiter>();
        var resetMinutes = configuration.GetValue("Identity:PasswordResetMinutes", 60);
        if (resetMinutes is < 1 or > 1440)
            throw new InvalidOperationException("Password reset lifetime must be between 1 and 1440 minutes.");
        services.Configure<PasswordResetOptions>(options => options.TokenLifespan = TimeSpan.FromMinutes(resetMinutes));
        services.AddIdentityAccess(configuration);
        services.AddScoped<PasswordRecovery>();
        services.AddScoped<IdentitySetup>();
        services.AddScoped<IWorkspaceContributor, IdentityWorkspaces>();
        services.AddScoped<WorkspaceDiscovery>();

        services.AddDbContext<KonakiIdentityDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable(
                    "__EFMigrationsHistory", "identity")));

        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.User.RequireUniqueEmail = true;

            options.Password.RequiredLength = 12;
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireNonAlphanumeric = true;

            options.SignIn.RequireConfirmedEmail = true;
            options.Tokens.EmailConfirmationTokenProvider = EmailVerificationTokenOptions.Provider;
            options.Tokens.PasswordResetTokenProvider = PasswordResetOptions.Provider;

            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan =
                TimeSpan.FromMinutes(15);
        })
        .AddRoles<ApplicationRole>()
        .AddEntityFrameworkStores<KonakiIdentityDbContext>()
        .AddSignInManager()
        .AddDefaultTokenProviders()
        .AddTokenProvider<EmailVerificationTokenProvider>(EmailVerificationTokenOptions.Provider)
        .AddTokenProvider<PasswordResetTokenProvider>(PasswordResetOptions.Provider);
        services.AddScoped<IAuthService, AuthService>();
        return services;
    }
}

using System.Security.Claims;
using Konaki.Identity.Domain.Enums;
using Konaki.Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Konaki.Identity.Infrastructure.Authentication;

public static class IdentityAccess
{
    public static Guid UserId(this ClaimsPrincipal principal) => Guid.Parse(principal.FindFirstValue("sub")!);
    public static Guid SessionId(this ClaimsPrincipal principal) => Guid.Parse(principal.FindFirstValue("sid")!);

    public static IServiceCollection AddIdentityAccess(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TokenOptions>().Bind(configuration.GetSection("Tokens"))
            .Validate(value => TokenIssuer.KeyBytes(value.SigningKey).Length >= 32
                && !string.IsNullOrWhiteSpace(value.Issuer) && !string.IsNullOrWhiteSpace(value.Audience)
                && value.AccessMinutes is > 0 and <= 60 && value.RefreshDays is > 0 and <= 30
                && value.RememberDays >= value.RefreshDays && value.RememberDays <= 90,
                "Configure a base64 signing key of at least 32 bytes and valid token lifetimes.")
            .ValidateOnStart();
        services.AddScoped<TokenIssuer>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<TokenOptions>>((jwt, options) =>
            {
                var settings = options.Value;
                jwt.MapInboundClaims = false;
                jwt.IncludeErrorDetails = false;
                jwt.TokenValidationParameters = new()
                {
                    ValidIssuer = settings.Issuer,
                    ValidAudience = settings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(TokenIssuer.KeyBytes(settings.SigningKey)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(10),
                };
                jwt.Events = new JwtBearerEvents { OnTokenValidated = ValidateSession };
            });
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
            foreach (var permission in PermissionCatalogue.Keys)
                options.AddPolicy(permission, policy => policy.RequireAuthenticatedUser()
                    .AddRequirements(new PermissionRequirement(permission)));
        });
        services.AddScoped<IAuthorizationHandler, PermissionHandler>();
        services.AddScoped<AccessPermissions>();
        services.AddScoped<SessionService>();
        return services;
    }

    private static async Task ValidateSession(TokenValidatedContext context)
    {
        var principal = context.Principal!;
        if (!Guid.TryParse(principal.FindFirstValue("sub"), out var userId)
            || !Guid.TryParse(principal.FindFirstValue("sid"), out var sessionId)
            || !Guid.TryParse(principal.FindFirstValue("jti"), out _)
            || !long.TryParse(principal.FindFirstValue("iat"), out _))
        {
            context.Fail("Invalid token claims.");
            return;
        }

        var database = context.HttpContext.RequestServices.GetRequiredService<KonakiIdentityDbContext>();
        var now = DateTime.UtcNow;
        var active = await (from session in database.AccessSessions
                            join user in database.Users on session.UserId equals user.Id
                            where session.Id == sessionId && user.Id == userId
                                && session.RevokedAt == null && session.ExpiresAt > now
                                && user.EmailConfirmed && user.Status == AccountStatus.Active
                                && session.SecurityStamp == user.SecurityStamp
                            select session.Id).AnyAsync(context.HttpContext.RequestAborted);
        if (!active) context.Fail("Session is unavailable.");
    }
}

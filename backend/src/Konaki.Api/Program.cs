
using Konaki.Identity;
using Konaki.Marketplace;
using Konaki.Marketplace.Presentation;
using Konaki.Identity.Presentation.Controllers;
using Konaki.Infrastructure;
using System.Threading.RateLimiting;
using Konaki.Identity.Infrastructure.Authentication;


var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddApplicationPart(typeof(AuthController).Assembly)
    .AddApplicationPart(typeof(ProvidersController).Assembly);

builder.Services.AddOpenApi();

builder.Services.AddIdentityModule(builder.Configuration, builder.Environment);

builder.Services.AddMarketplace(builder.Configuration);
builder.Services.AddScoped<IProviderWorkspace, Konaki.Api.ProviderWorkspaceSelection>();
builder.Services.AddScoped<IAccountContentDeletion, Konaki.Api.AccountContentDeletion>();
builder.Services.AddHostedService<Konaki.Api.AccountFileCleanup>();
builder.Services.AddScoped<IWorkspaceContributor, Konaki.Api.MarketplaceWorkspaces>();
builder.Services.AddScoped<Konaki.Marketplace.Application.IProviderAccountDates, Konaki.Api.ProviderAccountDates>();
builder.Services.AddHostedService<Konaki.Api.MarketplaceVerificationMail>();
builder.Services.AddHostedService<Konaki.Api.MarketplaceSubscriptionMail>();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    foreach (var (policy, permits) in new[] { ("verification-resend", 20), ("login", 30),
        ("password-recovery", 20), ("authentication-refresh", 120), ("marketplace-presence", 360), ("marketplace-bidding", 90), ("marketplace-contact-reveal", 60), ("marketplace-service-requests", 30) })
    {
        options.AddPolicy(policy, context => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits, Window = TimeSpan.FromMinutes(1), AutoReplenishment = true,
            }));
    }
});

var app = builder.Build();

if (args is ["bootstrap-admin"])
{
    using var scope = app.Services.CreateScope();
    var email = Environment.GetEnvironmentVariable("KONAKI_BOOTSTRAP_EMAIL");
    var password = await Console.In.ReadLineAsync();
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        throw new InvalidOperationException("Set KONAKI_BOOTSTRAP_EMAIL and pass the password on standard input.");
    await scope.ServiceProvider.GetRequiredService<IdentitySetup>().GrantFirstAdministratorAsync(email, password);
    Console.WriteLine("SuperAdmin bootstrap completed.");
    return;
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();

app.Run();

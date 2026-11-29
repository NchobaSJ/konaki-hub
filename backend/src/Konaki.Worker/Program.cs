using Konaki.Identity.Application.Services;
using Konaki.Identity.Infrastructure.Persistence;
using Konaki.Infrastructure;
using Konaki.Marketplace;
using Konaki.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);
var connection = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Database connection string is missing.");
builder.Services.AddDbContext<KonakiIdentityDbContext>(options => options.UseNpgsql(connection));
builder.Services.AddOptions<VerificationLinkOptions>().Bind(builder.Configuration.GetSection("Application"))
    .Validate(options => Uri.TryCreate(options.FrontendBaseUrl, UriKind.Absolute, out var url)
        && (url.Scheme == Uri.UriSchemeHttps || (builder.Environment.IsDevelopment() && url.Scheme == Uri.UriSchemeHttp && url.IsLoopback))
        && url.UserInfo.Length == 0 && url.Query.Length == 0 && url.Fragment.Length == 0,
        "The frontend base URL must be HTTPS, or a loopback HTTP URL in development.")
    .ValidateOnStart();
builder.Services.AddMarketplace(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddHostedService<MarketplaceJobMatchingWorker>();
await builder.Build().RunAsync();

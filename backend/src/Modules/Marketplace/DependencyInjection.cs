using Konaki.Marketplace.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Konaki.Marketplace;

public static class DependencyInjection
{
    public static IServiceCollection AddMarketplace(this IServiceCollection services, IConfiguration configuration) =>
        services.AddDbContext<MarketplaceDbContext>(options => options.UseNpgsql(
            configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Database connection string is missing."),
            postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", "marketplace")))
        .AddSingleton<IObjectStorage>(_ => new FileObjectStorage(configuration["Marketplace:MediaPath"] ?? "/var/lib/konaki/media"))
        .AddSingleton<PhotoProcessor>()
        .AddOptions<SubscriptionLifecycleOptions>().Bind(configuration.GetSection("Marketplace:Subscriptions"))
        .Validate(options => options.GraceDays is >= 0 and <= 30
            && (options.ReminderDays is null || (options.ReminderDays.Length <= 10
                && options.ReminderDays.All(day => day is >= 1 and <= 28))), "Invalid subscription grace period or reminder schedule.")
        .ValidateOnStart().Services
        .AddScoped<SubscriptionAccess>()
        .AddScoped<BookingCalendar>()
        .AddScoped<BillingCheckout>()
        .AddSingleton<IPaymentGateway, SimulatedPaymentGateway>()
        .AddHostedService<SimulatedPaymentWorker>();
}

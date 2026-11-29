using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Konaki.Marketplace.Infrastructure;

public interface IPaymentGateway
{
    bool IsEnabled { get; }
    string Resolve(string scenario);
}

public sealed class SimulatedPaymentGateway(IHostEnvironment environment, IConfiguration configuration) : IPaymentGateway
{
    public bool IsEnabled => environment.IsDevelopment() && configuration.GetValue<bool>("Marketplace:EnableSimulatedPayments");
    public string Resolve(string scenario) => IsEnabled ? scenario switch
    {
        "success" => "Succeeded",
        "failure" => "Failed",
        "cancel" => "Cancelled",
        "expire" => "Expired",
        "pending" or "delayed" => "Pending",
        _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
    } : throw new InvalidOperationException("Simulated payments are disabled.");
}

public sealed class BillingCheckout(MarketplaceDbContext database, IPaymentGateway gateway)
{
    public const int MaxCategoryAddOns = 4;

    public async Task<ProviderProfile?> Lock(Guid id, Guid? owner, CancellationToken ct) =>
        (await database.Providers.FromSqlInterpolated(
            $"SELECT * FROM marketplace.providers WHERE \"Id\" = {id} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault(row => owner == null || row.OwnerId == owner);

    public async Task<SimulatedCheckout?> ResolveAsync(Guid id, Guid? owner, string scenario, CancellationToken ct)
    {
        if (!gateway.IsEnabled) return null;
        var locator = await database.Checkouts.AsNoTracking().Where(row => row.Id == id && (owner == null || row.OwnerId == owner))
            .Select(row => (Guid?)row.ProviderId).SingleOrDefaultAsync(ct);
        if (locator is null) return null;
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var provider = await Lock(locator.Value, owner, ct);
        if (provider is null) return null;
        var payment = await database.Checkouts.SingleAsync(row => row.Id == id, ct);
        if (payment.Status != "Pending") return payment;

        var now = DateTime.UtcNow;
        if (owner is null && payment.ExpiresAt > now && !(payment.ConfirmAt <= now)) return payment;
        payment.Status = payment.ExpiresAt <= now ? "Expired" : gateway.Resolve(scenario);
        if (payment.Status == "Pending")
        {
            if (scenario == "delayed") payment.ConfirmAt ??= now.AddSeconds(10);
        }
        else
        {
            payment.SettledAt = now;
            if (payment.Status == "Succeeded" && !await Activate(payment, provider, now, ct))
                payment.Status = "Superseded";
        }
        if (payment.Status is "Succeeded" or "Failed")
            database.SubscriptionMessages.Add(new SubscriptionMessage
            {
                Id = Guid.NewGuid(), ProviderId = payment.ProviderId, ReadyAt = now,
                Kind = payment.Status == "Failed" ? "PaymentFailed" : payment.Operation switch
                {
                    "Upgrade" => "Upgrade", "Downgrade" => "Downgrade", "Renewal" => "Renewal", _ => "Activated",
                },
            });
        await database.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return payment;
    }

    private async Task<bool> Activate(SimulatedCheckout payment, ProviderProfile provider, DateTime now, CancellationToken ct)
    {
        var current = await database.SubscriptionTerms.Where(row => row.ProviderId == provider.Id
                && row.StartsAt <= now && row.EndsAt > now).SingleOrDefaultAsync(ct);
        var previous = payment.BaseTermId is { } previousId
            ? await database.SubscriptionTerms.SingleOrDefaultAsync(row => row.Id == previousId && row.ProviderId == provider.Id, ct)
            : null;
        if (current is not null && current.Id != previous?.Id) return false;
        if (payment.Operation == "AddOn")
        {
            if (current is null || current.Plan != "Basic" || current.AddOnCount >= MaxCategoryAddOns
                || current.CategoryLimit is null || current.CancelledAt is not null) return false;
            current.CategoryLimit = Math.Min(MarketplaceCatalogue.Categories.Length, current.CategoryLimit.Value + payment.ExtraCategories);
            current.AddOnCount++;
            payment.AppliedTermId = current.Id;
            return true;
        }

        if (await database.SubscriptionTerms.AnyAsync(row => row.ProviderId == provider.Id && row.StartsAt > now, ct))
            return false;
        if (payment.BaseTermId is not null && previous is null) return false;
        var starts = current is not null && payment.Operation is "Renewal" or "Downgrade" ? current.EndsAt : now;
        if (current is not null && payment.Operation == "Upgrade") current.EndsAt = now;
        var term = new SubscriptionTerm
        {
            Id = Guid.NewGuid(), ProviderId = provider.Id, Plan = payment.Plan, CategoryLimit = payment.CategoryLimit,
            StartsAt = starts, EndsAt = starts.AddMonths(1),
            Categories = (previous?.Categories ?? []).Where(key => key != provider.Category)
                .Take(payment.CategoryLimit is { } limit ? Math.Max(0, limit - 1) : int.MaxValue).ToArray(),
        };
        database.SubscriptionTerms.Add(term);
        payment.AppliedTermId = term.Id;
        return true;
    }
}

public sealed class SimulatedPaymentWorker(IServiceScopeFactory scopes, IPaymentGateway gateway,
    ILogger<SimulatedPaymentWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!gateway.IsEnabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var database = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();
                var service = scope.ServiceProvider.GetRequiredService<BillingCheckout>();
                var now = DateTime.UtcNow;
                var work = await database.Checkouts.AsNoTracking().Where(row => row.Status == "Pending"
                        && (row.ExpiresAt <= now || row.ConfirmAt <= now)).OrderBy(row => row.CreatedAt)
                    .Select(row => row.Id).Take(20).ToArrayAsync(ct);
                foreach (var id in work) await service.ResolveAsync(id, null, "success", ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            { logger.LogWarning("Simulated payment processing failed ({ErrorType}).", e.GetType().Name); }
        }
    }
}

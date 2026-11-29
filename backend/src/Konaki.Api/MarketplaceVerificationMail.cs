using Konaki.Identity.Infrastructure.Persistence;
using Konaki.Marketplace.Infrastructure;
using Konaki.Shared.Abstractions.Email;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Api;

public sealed class MarketplaceVerificationMail(IServiceScopeFactory scopes, ILogger<MarketplaceVerificationMail> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { await ProcessAsync(stoppingToken); }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            { logger.LogWarning("Marketplace verification email work failed ({ErrorType}).", error.GetType().Name); }
        }
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var marketplace = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();
        var identity = scope.ServiceProvider.GetRequiredService<KonakiIdentityDbContext>();
        var mail = scope.ServiceProvider.GetRequiredService<IEmailService>();
        var now = DateTime.UtcNow;
        var awaiting = await marketplace.Verifications.AsNoTracking().Where(row => row.ReviewedAt != null
            && row.EmailSentAt == null && (row.RetryEmailAt == null || row.RetryEmailAt <= now))
            .OrderBy(row => row.ReviewedAt).Take(15).ToArrayAsync(ct);
        foreach (var item in awaiting)
        {
            var lease = DateTime.UtcNow.AddMinutes(5);
            var row = marketplace.Verifications.Where(row => row.Id == item.Id && row.EmailSentAt == null);
            if (await row.Where(row => row.RetryEmailAt == null || row.RetryEmailAt <= now)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.RetryEmailAt, lease), ct) != 1) continue;
            var address = await identity.Users.Where(user => user.Id == item.OwnerId && user.EmailConfirmed)
                .Select(user => user.Email).SingleOrDefaultAsync(ct);
            if (address is null) continue;
            const string message = "A reviewer has updated your provider verification. Sign in to Konaki and open Provider profile to see the decision.";
            try
            {
                await mail.SendAsync(address, "Your Konaki provider verification was reviewed", $"<p>{message}</p>", ct, message);
                await row.ExecuteUpdateAsync(update => update.SetProperty(row => row.EmailSentAt, DateTime.UtcNow), ct);
            }
            catch (EmailDeliveryException) { logger.LogWarning("Will retry verification email for {VerificationId}.", item.Id); }
        }
    }
}

using Konaki.Identity.Infrastructure.Persistence;
using Konaki.Marketplace.Infrastructure;
using Konaki.Shared.Abstractions.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Konaki.Api;

public sealed class MarketplaceSubscriptionMail(IServiceScopeFactory scopes, IOptions<SubscriptionLifecycleOptions> settings,
    ILogger<MarketplaceSubscriptionMail> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!settings.Value.SendReminders) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try { await ProcessAsync(ct); }
            catch (Exception error) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Marketplace subscription email work failed ({ErrorType}).", error.GetType().Name);
            }
        }
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();
        var identity = scope.ServiceProvider.GetRequiredService<KonakiIdentityDbContext>();
        var mail = scope.ServiceProvider.GetRequiredService<IEmailService>();
        var now = DateTime.UtcNow;
        var messages = await database.SubscriptionMessages.AsNoTracking().Where(row => row.CompletedAt == null && row.ReadyAt <= now)
            .OrderBy(row => row.ReadyAt).Take(25).ToArrayAsync(ct);
        foreach (var message in messages)
        {
            var attempt = message.Attempts + 1;
            var entry = database.SubscriptionMessages.Where(row => row.Id == message.Id && row.CompletedAt == null);
            if (await entry.Where(row => row.ReadyAt <= now && row.Attempts == message.Attempts)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadyAt, now.AddMinutes(5))
                    .SetProperty(row => row.Attempts, attempt), ct) != 1) continue;
            var owner = await database.Providers.Where(row => row.Id == message.ProviderId)
                .Select(row => row.OwnerId).SingleOrDefaultAsync(ct);
            var address = await identity.Users.Where(user => user.Id == owner && user.EmailConfirmed)
                .Select(user => user.Email).SingleOrDefaultAsync(ct);
            var send = message.Kind switch
            {
                "TrialEnding" => await database.SubscriptionTerms.AnyAsync(row => row.ProviderId == message.ProviderId
                    && row.IsTrial && row.StartsAt <= now && row.EndsAt > now, ct),
                "TrialExpired" => !await database.SubscriptionTerms.AnyAsync(row => row.ProviderId == message.ProviderId
                    && row.StartsAt <= now && row.EndsAt > now, ct),
                _ => true,
            };
            try
            {
                if (send && address is not null)
                {
                    var copy = message.Kind switch
                    {
                        "FreeActivated" => "Free Forever is available. Publish your business and start receiving direct enquiries.",
                        "TrialStarted" => "Your 14-day Pro trial has started. No payment is required.",
                        "TrialEnding" => "Your Pro trial ends soon. Review your plan in Subscriptions.",
                        "TrialExpired" => "Your trial has ended. Free Forever is now active.",
                        "PaymentFailed" => "Your simulated payment failed. Your plan was not changed.",
                        "Upgrade" => "Your simulated payment succeeded and your new paid term is active.",
                        "Downgrade" => "Your simulated payment succeeded. Your lower plan starts at the end of the current term.",
                        "Renewal" => "Your simulated renewal payment succeeded and the next term is scheduled.",
                        _ => "Your simulated payment succeeded. Your paid term is active.",
                    };
                    await mail.SendAsync(address, "Konaki Marketplace subscription update", $"<h1>Konaki</h1><p>{copy}</p>", ct, copy);
                }
                await entry.Where(row => row.Attempts == attempt)
                    .ExecuteUpdateAsync(update => update.SetProperty(row => row.CompletedAt, DateTime.UtcNow), ct);
            }
            catch (EmailDeliveryException)
            {
                logger.LogWarning("Will retry subscription update {MessageId}.", message.Id);
            }
        }
        var milestones = (settings.Value.ReminderDays ?? [7, 3, 1]).Distinct().OrderDescending().Append(0).ToArray();

        for (var index = 0; index < milestones.Length; index++)
        {
            var days = milestones[index];
            var earliestEnd = days == 0 ? now.AddDays(-1) : now.AddDays(milestones[index + 1]);
            var latestEnd = now.AddDays(days);
            var eligible = database.SubscriptionTerms.AsNoTracking().Where(term => !term.Complimentary && term.StartsAt <= now
                && ((term.EndsAt > earliestEnd && term.EndsAt <= latestEnd && term.CancelledAt == null)
                    || (days == 0 && term.CancelledAt != null && term.EndsAt > now.AddDays(-1) && term.EndsAt <= now))
                && !database.SubscriptionTerms.Any(successor => successor.ProviderId == term.ProviderId
                    && successor.StartsAt > term.StartsAt));
            var candidates = await (from term in eligible
                join provider in database.Providers on term.ProviderId equals provider.Id
                where !database.SubscriptionNotices.Any(notice => notice.TermId == term.Id && notice.DaysBeforeEnd == days
                    && (notice.CompletedAt != null || notice.RetryAt > now))
                orderby term.EndsAt
                select new { term.Id, provider.OwnerId }).Take(15).ToArrayAsync(ct);

            foreach (var candidate in candidates)
            {
                var lease = DateTime.UtcNow.AddMinutes(5);
                lease = lease.AddTicks(-(lease.Ticks % 10));
                await database.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO billing.subscription_notices ("TermId", "DaysBeforeEnd")
                    VALUES ({candidate.Id}, {days}) ON CONFLICT DO NOTHING
                    """, ct);
                var notice = database.SubscriptionNotices.Where(row => row.TermId == candidate.Id && row.DaysBeforeEnd == days);
                if (await notice.Where(row => row.CompletedAt == null && (row.RetryAt == null || row.RetryAt <= now))
                    .ExecuteUpdateAsync(update => update.SetProperty(row => row.RetryAt, lease), ct) != 1) continue;

                var address = await identity.Users.Where(user => user.Id == candidate.OwnerId && user.EmailConfirmed)
                    .Select(user => user.Email).SingleOrDefaultAsync(ct);
                try
                {
                    if (address is not null && await eligible.AnyAsync(term => term.Id == candidate.Id, ct))
                    {
                        var subject = days == 0 ? "Your Konaki subscription has expired" : "Your Konaki subscription is due for renewal";
                        var message = days == 0
                            ? "Your paid term has ended and Free Forever is now active. Sign in to Konaki to manage your plan."
                            : "Your subscription is nearing its renewal date. Sign in to Konaki and open Subscriptions to review the date and renew.";
                        await mail.SendAsync(address, subject, $"<p>{message}</p>", ct, message);
                    }
                    await notice.Where(row => row.RetryAt == lease)
                        .ExecuteUpdateAsync(update => update.SetProperty(row => row.CompletedAt, DateTime.UtcNow), ct);
                }
                catch (EmailDeliveryException)
                {
                    logger.LogWarning("Will retry marketplace subscription email for term {TermId}.", candidate.Id);
                }
            }
        }
    }
}

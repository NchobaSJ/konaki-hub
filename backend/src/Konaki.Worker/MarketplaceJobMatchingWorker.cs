using System.Net;
using Konaki.Identity.Application.Services;
using Konaki.Identity.Domain.Enums;
using Konaki.Identity.Infrastructure.Persistence;
using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Infrastructure;
using Konaki.Shared.Abstractions.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Konaki.Worker;

public sealed class MarketplaceJobMatchingWorker(IServiceScopeFactory scopes, IOptions<VerificationLinkOptions> links,
    ILogger<MarketplaceJobMatchingWorker> logger) : BackgroundService
{
    private const int BatchSize = 100;
    private const int MaxAttempts = 6;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try { await ProcessAsync(ct); }
            catch (Exception error) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Marketplace matching poll failed ({ErrorType}).", error.GetType().Name);
            }
        }
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var database = services.GetRequiredService<MarketplaceDbContext>();
        var identity = services.GetRequiredService<KonakiIdentityDbContext>();
        var mail = services.GetRequiredService<IEmailService>();
        var now = DateTime.UtcNow;
        var events = await database.JobPublishedEvents.AsNoTracking().Where(row => row.FinishedAt == null && row.ReadyAt <= now)
            .OrderBy(row => row.ReadyAt).Take(10).ToArrayAsync(ct);
        foreach (var item in events)
            await MatchAsync(database, identity, item, ct);

        var emails = await database.JobMatches.AsNoTracking().Where(row => row.EmailStatus == "Pending" && row.EmailReadyAt <= now)
            .OrderBy(row => row.EmailReadyAt).Take(20).ToArrayAsync(ct);
        foreach (var item in emails)
            await SendAsync(database, identity, mail, item, ct);

        var awards = await database.AwardNotices.AsNoTracking()
            .Where(row => row.EmailStatus == "Pending" && row.EmailReadyAt <= now)
            .OrderBy(row => row.EmailReadyAt).Take(20).ToArrayAsync(ct);
        foreach (var award in awards)
            await SendAwardAsync(database, identity, mail, award, ct);

        var reminders = await database.BookingReminders.AsNoTracking()
            .Where(row => row.Status == "Pending" && row.ReadyAt <= now)
            .OrderBy(row => row.ReadyAt).Take(20).ToArrayAsync(ct);
        foreach (var reminder in reminders)
            await SendReminderAsync(database, identity, mail, reminder, ct);
    }

    private async Task MatchAsync(MarketplaceDbContext database, KonakiIdentityDbContext identity, JobPublishedEvent item, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var attempt = item.Attempts + 1;
        var claim = database.JobPublishedEvents.Where(row => row.JobId == item.JobId && row.FinishedAt == null
            && row.ReadyAt <= now && row.Attempts == item.Attempts && row.Cursor == item.Cursor);
        if (await claim.ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadyAt, now.AddMinutes(5))
            .SetProperty(row => row.Attempts, attempt), ct) != 1) return;

        var owned = database.JobPublishedEvents.Where(row => row.JobId == item.JobId && row.FinishedAt == null
            && row.Attempts == attempt && row.Cursor == item.Cursor);
        try
        {
            await using var tx = await database.Database.BeginTransactionAsync(ct);
            var job = await database.Jobs.AsNoTracking().SingleAsync(row => row.Id == item.JobId, ct);
            var matches = JobMatching.IsOpen(job, now)
                ? await JobMatching.Candidates(database, job, now).Where(row => row.ProviderId.CompareTo(item.Cursor) > 0)
                    .OrderBy(row => row.ProviderId).Take(BatchSize).ToArrayAsync(ct)
                : [];
            var finished = matches.Length < BatchSize;
            var cursor = matches.LastOrDefault()?.ProviderId ?? item.Cursor;
            if (await owned.ExecuteUpdateAsync(update => update.SetProperty(row => row.Cursor, cursor)
                .SetProperty(row => row.FinishedAt, finished ? now : (DateTime?)null)
                .SetProperty(row => row.Attempts, 0).SetProperty(row => row.ReadyAt, now), ct) != 1) return;

            var owners = matches.Select(row => row.OwnerId).ToArray();
            var activeOwners = await identity.Users.Where(user => owners.Contains(user.Id) && user.EmailConfirmed
                && user.Status == AccountStatus.Active).Select(user => user.Id).ToListAsync(ct);
            var active = activeOwners.ToHashSet();
            foreach (var candidate in matches.Where(row => active.Contains(row.OwnerId)))
            {
                database.JobMatches.Add(new JobMatch
                {
                    JobId = job.Id, ProviderId = candidate.ProviderId, InApp = candidate.InApp, CreatedAt = now,
                    EmailStatus = candidate.Email ? "Pending" : "Disabled", EmailReadyAt = now,
                });
            }
            await database.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (Exception error) when (!ct.IsCancellationRequested)
        {
            database.ChangeTracker.Clear();
            await owned.ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadyAt, RetryAt(attempt))
                .SetProperty(row => row.FinishedAt, attempt >= MaxAttempts ? DateTime.UtcNow : (DateTime?)null)
                .SetProperty(row => row.Failed, attempt >= MaxAttempts), ct);
            logger.LogWarning("Job matching attempt {Attempt} failed for {JobId} ({ErrorType}).", attempt, item.JobId, error.GetType().Name);
        }
    }

    private async Task SendAsync(MarketplaceDbContext database, KonakiIdentityDbContext identity, IEmailService mail,
        JobMatch item, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var attempt = item.EmailAttempts + 1;
        var pending = database.JobMatches.Where(row => row.JobId == item.JobId && row.ProviderId == item.ProviderId
            && row.EmailStatus == "Pending");
        if (await pending.Where(row => row.EmailAttempts == item.EmailAttempts && row.EmailReadyAt <= now)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.EmailReadyAt, now.AddMinutes(5))
                .SetProperty(row => row.EmailAttempts, attempt), ct) != 1) return;
        var owned = pending.Where(row => row.EmailAttempts == attempt);
        try
        {
            var job = await database.Jobs.AsNoTracking().SingleAsync(row => row.Id == item.JobId, ct);
            var candidate = JobMatching.IsOpen(job, now)
                ? await JobMatching.Candidates(database, job, now).SingleOrDefaultAsync(row => row.ProviderId == item.ProviderId && row.Email, ct)
                : null;
            var address = candidate is null ? null : await identity.Users
                .Where(user => user.Id == candidate.OwnerId && user.EmailConfirmed && user.Status == AccountStatus.Active)
                .Select(user => user.Email).SingleOrDefaultAsync(ct);
            if (address is null)
            {
                await owned.ExecuteUpdateAsync(update => update.SetProperty(row => row.EmailStatus, "Suppressed"), ct);
                return;
            }
            var url = links.Value.FrontendBaseUrl.TrimEnd('/') + $"/marketplace/opportunities/{job.Id}";
            var preferences = links.Value.FrontendBaseUrl.TrimEnd('/') + "/marketplace/alerts";
            var category = Konaki.Marketplace.Application.MarketplaceCatalogue.Categories
                .FirstOrDefault(item => item.Key == job.Category).Label ?? job.Category;
            var title = Konaki.Marketplace.Application.MarketplaceCatalogue.ContainsContact(job.Title) ? "New job opportunity" : job.Title;
            var budget = job.Budget is decimal amount ? $"M{amount:0.00}" : "Open to quotations";
            var deadline = $"{job.Deadline.AddHours(2):dd MMM yyyy HH:mm} Lesotho time";
            var message = $"{title} · {category} · {job.District} · {budget} · Deadline {deadline}";
            var html = $"<div style=\"max-width:600px;margin:auto;font-family:Arial;color:#163e35\"><h1>Konaki Pro</h1>"
                + $"<h2>{WebUtility.HtmlEncode(title)}</h2><p>{WebUtility.HtmlEncode(message)}</p>"
                + $"<p><a style=\"background:#163e35;color:#fff;padding:12px;display:inline-block\" href=\"{WebUtility.HtmlEncode(url)}\">View job opportunity</a></p>"
                + $"<p>Included with Konaki Pro. <a href=\"{WebUtility.HtmlEncode(preferences)}\">Manage job alerts</a></p></div>";
            await mail.SendAsync(address, "New Konaki job opportunity", html, ct, $"{message}\n{url}\nManage alerts: {preferences}");
            await owned.ExecuteUpdateAsync(update => update.SetProperty(row => row.EmailStatus, "Sent")
                .SetProperty(row => row.EmailSentAt, DateTime.UtcNow), ct);
        }
        catch (Exception error) when (!ct.IsCancellationRequested)
        {
            await owned.ExecuteUpdateAsync(update => update.SetProperty(row => row.EmailReadyAt, RetryAt(attempt))
                .SetProperty(row => row.EmailStatus, attempt >= MaxAttempts ? "Failed" : "Pending"), ct);
            logger.LogWarning("Job alert email attempt {Attempt} failed for {JobId} and {ProviderId} ({ErrorType}).",
                attempt, item.JobId, item.ProviderId, error.GetType().Name);
        }
    }

    private async Task SendAwardAsync(MarketplaceDbContext database, KonakiIdentityDbContext identity, IEmailService mail,
        AwardNotice item, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var attempt = item.Attempts + 1;
        var pending = database.AwardNotices.Where(row => row.JobId == item.JobId && row.AccountId == item.AccountId
            && row.EmailStatus == "Pending");
        if (await pending.Where(row => row.Attempts == item.Attempts && row.EmailReadyAt <= now)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.EmailReadyAt, now.AddMinutes(5))
                .SetProperty(row => row.Attempts, attempt), ct) != 1) return;
        var owned = pending.Where(row => row.Attempts == attempt);
        try
        {
            var address = await identity.Users.Where(user => user.Id == item.AccountId && user.EmailConfirmed
                && user.Status == AccountStatus.Active).Select(user => user.Email).SingleOrDefaultAsync(ct);
            if (address is null)
            {
                await owned.ExecuteUpdateAsync(update => update.SetProperty(row => row.EmailStatus, "Suppressed"), ct);
                return;
            }

            var message = item.Selected ? "A Konaki customer accepted your quotation." : "A Konaki customer selected a different quotation.";
            var url = links.Value.FrontendBaseUrl.TrimEnd('/') + "/marketplace/bookings";
            await mail.SendAsync(address, "Your Konaki quotation outcome",
                $"<p>{message}</p><p><a href=\"{WebUtility.HtmlEncode(url)}\">Open Konaki bookings</a></p>",
                ct, $"{message} Open Konaki bookings: {url}");
            await owned.ExecuteUpdateAsync(update => update.SetProperty(row => row.EmailStatus, "Sent"), ct);
        }
        catch (Exception error) when (!ct.IsCancellationRequested)
        {
            var retry = RetryAt(attempt);
            await owned.ExecuteUpdateAsync(update => update.SetProperty(row => row.EmailReadyAt, retry)
                .SetProperty(row => row.EmailStatus, attempt >= MaxAttempts ? "Failed" : "Pending"), ct);
            logger.LogWarning("Quotation outcome delivery attempt {Attempt} failed for {JobId} ({ErrorType}).",
                attempt, item.JobId, error.GetType().Name);
        }
    }

    private async Task SendReminderAsync(MarketplaceDbContext database, KonakiIdentityDbContext identity, IEmailService mail,
        BookingReminder item, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var attempt = item.Attempts + 1;
        var pending = database.BookingReminders.Where(row => row.BookingId == item.BookingId
            && row.AppointmentAt == item.AppointmentAt && row.Customer == item.Customer && row.Status == "Pending");
        if (await pending.Where(row => row.Attempts == item.Attempts && row.ReadyAt <= now)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadyAt, now.AddMinutes(5))
                .SetProperty(row => row.Attempts, attempt), ct) != 1) return;
        var owned = pending.Where(row => row.Attempts == attempt);
        try
        {
            var account = await database.Bookings.Where(row => row.Id == item.BookingId && row.Status == "Confirmed"
                && row.ProposedAt == item.AppointmentAt && row.ProposedAt > now)
                .Select(row => (Guid?)(item.Customer ? row.Job.CustomerId : row.Provider.OwnerId)).SingleOrDefaultAsync(ct);
            var address = account is null ? null : await identity.Users.Where(user => user.Id == account
                && user.EmailConfirmed && user.Status == AccountStatus.Active).Select(user => user.Email).SingleOrDefaultAsync(ct);
            if (address is null)
            {
                await owned.ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, "Suppressed"), ct);
                return;
            }

            const string message = "You have a Konaki appointment coming up. Sign in to see your confirmed time and booking details.";
            var url = links.Value.FrontendBaseUrl.TrimEnd('/') + "/marketplace/bookings";
            await mail.SendAsync(address, "Konaki booking reminder",
                $"<p>{message}</p><p><a href=\"{WebUtility.HtmlEncode(url)}\">Open bookings</a></p>", ct, $"{message} {url}");
            await owned.ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, "Sent"), ct);
        }
        catch (Exception error) when (!ct.IsCancellationRequested)
        {
            var retry = RetryAt(attempt);
            await owned.ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadyAt, retry)
                .SetProperty(row => row.Status, attempt >= MaxAttempts ? "Failed" : "Pending"), ct);
            logger.LogWarning("Booking reminder attempt {Attempt} failed for {BookingId} ({ErrorType}).",
                attempt, item.BookingId, error.GetType().Name);
        }
    }

    private static DateTime RetryAt(int attempt) => DateTime.UtcNow.AddSeconds(15 * Math.Pow(2, Math.Min(attempt - 1, MaxAttempts)));
}

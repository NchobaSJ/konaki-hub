using System.ComponentModel.DataAnnotations;
using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Application;
using Konaki.Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Marketplace.Presentation;

[ApiController, Authorize, Route("api/marketplace/bookings")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookingsController(MarketplaceDbContext database, BookingCalendar calendar) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var account = User.AccountId();
        return Ok(await Visible().OrderByDescending(row => row.Quotation.AcceptedAt).Take(100)
            .Select(row => new
            {
                row.Id, row.Status, row.ProposedAt, row.ConfirmedAt, row.Version, row.RescheduleAt,
                row.RescheduleByCustomer, row.CompletionRequestedAt, row.CompletedAt, row.CancelledAt, row.CancellationReason,
                row.DurationMinutes, HasReview = database.BookingReviews.Any(review => review.BookingId == row.Id),
                HasReviewResponse = database.BookingReviews.Any(review => review.BookingId == row.Id && review.Response != null), row.QuotationId, row.JobId, IsOpenJob = row.Job.TargetProviderId == null, row.Job.Title, row.Quotation.Amount,
                ProviderName = row.Provider.Name, Customer = row.Job.CustomerId == account,
                BusinessPhone = row.Job.CustomerId == account && row.Provider.Status == "Published" && row.Provider.PublishPhone
                    ? row.Provider.BusinessPhone : null,
            }).ToArrayAsync(ct));
    }

    [HttpPut("{id:guid}/schedule")]
    public async Task<IActionResult> Schedule(Guid id, ScheduleInput input, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var proposed = input.ProposedAt.UtcDateTime;
        var expected = input.ExpectedAt?.UtcDateTime;
        if (proposed <= now || proposed > now.AddYears(1)) return BadRequest();
        var change = await Visible().Where(row => row.Id == id && row.Job.CustomerId == User.AccountId()
            && row.ProposedAt == expected && (row.Status == "AwaitingSchedule" || row.Status == "Proposed"))
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ProposedAt, proposed)
                .SetProperty(row => row.Status, "Proposed").SetProperty(row => row.Version, row => row.Version + 1), ct);
        return change == 1 ? NoContent() : Conflict();
    }

    [HttpPost("{id:guid}/confirm")]
    public Task<IActionResult> Confirm(Guid id, DecisionInput input, CancellationToken ct) => Decide(id, input, true, ct);

    [HttpPost("{id:guid}/decline")]
    public Task<IActionResult> Decline(Guid id, DecisionInput input, CancellationToken ct) => Decide(id, input, false, ct);

    private async Task<IActionResult> Decide(Guid id, DecisionInput input, bool confirm, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var expected = input.ProposedAt.UtcDateTime;
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        BookingCalendar.Slot? slot = null;
        if (confirm)
        {
            var provider = await Visible().Where(row => row.Id == id && row.Provider.OwnerId == User.AccountId()
                && row.Status == "Proposed" && row.ProposedAt == expected)
                .Select(row => (Guid?)row.ProviderId).SingleOrDefaultAsync(ct);
            if (provider is null) return Result(0);
            await calendar.LockAsync(provider.Value, ct);
            slot = await calendar.CheckAsync(provider.Value, id, expected, DateTime.UtcNow, ct);
            if (slot is null) return Unavailable();
        }
        var duration = slot?.Duration ?? 60;
        var buffer = slot?.Buffer ?? 0;
        var change = await Visible().Where(row => row.Id == id && row.Provider.OwnerId == User.AccountId()
            && row.Status == "Proposed" && row.ProposedAt == expected && (!confirm || row.ProposedAt > now))
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, confirm ? "Confirmed" : "AwaitingSchedule")
                .SetProperty(row => row.ConfirmedAt, confirm ? now : (DateTime?)null)
                .SetProperty(row => row.ProposedAt, confirm ? expected : (DateTime?)null)
                .SetProperty(row => row.DurationMinutes, duration)
                .SetProperty(row => row.BufferMinutes, buffer)
                .SetProperty(row => row.Version, row => row.Version + 1), ct);
        if (change != 1) return Result(0);
        if (confirm) await calendar.QueueRemindersAsync(id, expected, now, ct);
        await NotifyCustomer(id, confirm ? "BookingConfirmed" : "BookingTimeDeclined", ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPut("{id:guid}/reschedule")]
    public async Task<IActionResult> Reschedule(Guid id, RescheduleInput input, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var account = User.AccountId();
        var proposed = input.ProposedAt.UtcDateTime;
        if (proposed <= now || proposed > now.AddYears(1)) return BadRequest();
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var customer = await Visible().AnyAsync(row => row.Id == id && row.Job.CustomerId == account, ct);
        var changed = await AtVersion(id, input.Version).Where(row => row.Status == "Confirmed"
                && row.ProposedAt > now && row.ProposedAt != proposed
                && (row.RescheduleAt == null || row.RescheduleAt <= now || row.RescheduleByCustomer == customer))
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.RescheduleAt, proposed)
                .SetProperty(row => row.RescheduleByCustomer, customer)
                .SetProperty(row => row.Version, row => row.Version + 1), ct);
        if (changed != 1) return Result(0);
        if (!customer) await NotifyCustomer(id, "BookingRescheduleRequested", ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/reschedule/respond")]
    public async Task<IActionResult> Respond(Guid id, ResponseInput input, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var customer = User.AccountId();
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var eligible = AtVersion(id, input.Version).Where(row => row.Status == "Confirmed" && row.RescheduleAt != null
            && row.RescheduleByCustomer != (row.Job.CustomerId == customer));
        var proposal = await eligible.Select(row => new { row.ProviderId, At = row.RescheduleAt }).SingleOrDefaultAsync(ct);
        if (proposal?.At is not { } appointment) return Result(0);
        BookingCalendar.Slot? slot = null;
        if (input.Accept)
        {
            await calendar.LockAsync(proposal.ProviderId, ct);
            slot = await calendar.CheckAsync(proposal.ProviderId, id, appointment, DateTime.UtcNow, ct);
            if (slot is null) return Unavailable();
        }
        var duration = slot?.Duration ?? 60;
        var buffer = slot?.Buffer ?? 0;
        var changed = await eligible.Where(row => !input.Accept || (row.RescheduleAt > now && row.ProposedAt > now))
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ProposedAt, row => input.Accept ? row.RescheduleAt : row.ProposedAt)
                .SetProperty(row => row.ConfirmedAt, row => input.Accept ? now : row.ConfirmedAt)
                .SetProperty(row => row.DurationMinutes, row => input.Accept ? duration : row.DurationMinutes)
                .SetProperty(row => row.BufferMinutes, row => input.Accept ? buffer : row.BufferMinutes)
                .SetProperty(row => row.RescheduleAt, (DateTime?)null)
                .SetProperty(row => row.RescheduleByCustomer, (bool?)null)
                .SetProperty(row => row.Version, row => row.Version + 1), ct);
        if (changed != 1) return Result(0);
        if (input.Accept) await calendar.QueueRemindersAsync(id, appointment, now, ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancelInput input, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var account = User.AccountId();
        if (MarketplaceCatalogue.ContainsContact(input.Reason)) return BadRequest(new { message = "Leave contact details out of the reason." });
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var customer = await Visible().AnyAsync(row => row.Id == id && row.Job.CustomerId == account, ct);
        var changed = await AtVersion(id, input.Version).Where(row => row.Status == "AwaitingSchedule" || row.Status == "Proposed"
                || (row.Status == "Confirmed" && row.ProposedAt > now))
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, "Cancelled")
                .SetProperty(row => row.CancelledAt, now)
                .SetProperty(row => row.CancelledByCustomer, customer)
                .SetProperty(row => row.CancellationReason, input.Reason.Trim())
                .SetProperty(row => row.RescheduleAt, (DateTime?)null)
                .SetProperty(row => row.RescheduleByCustomer, (bool?)null)
                .SetProperty(row => row.Version, row => row.Version + 1), ct);
        if (changed != 1) return Result(0);
        if (!customer) await NotifyCustomer(id, "BookingCancelled", ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private IActionResult Unavailable() => Conflict(new { message = "That time is outside the provider’s availability or overlaps an appointment. Choose another time." });

    public sealed record CancelInput([Range(1, int.MaxValue)] int Version, [Required, StringLength(500)] string Reason);

    [HttpPost("{id:guid}/completion")]
    public async Task<IActionResult> Complete(Guid id, VersionInput input, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var changed = await AtVersion(id, input.Version).Where(row => row.Provider.OwnerId == User.AccountId()
                && row.Status == "Confirmed" && row.ProposedAt <= now)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, "CompletionRequested")
                .SetProperty(row => row.CompletionRequestedAt, now)
                .SetProperty(row => row.RescheduleAt, (DateTime?)null)
                .SetProperty(row => row.RescheduleByCustomer, (bool?)null)
                .SetProperty(row => row.Version, row => row.Version + 1), ct);
        if (changed != 1) return Result(0);
        await NotifyCustomer(id, "BookingCompletionRequested", ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/completion/respond")]
    public async Task<IActionResult> RespondToCompletion(Guid id, ResponseInput input, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var changed = await AtVersion(id, input.Version).Where(row => row.Job.CustomerId == User.AccountId()
                && row.Status == "CompletionRequested")
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, input.Accept ? "Completed" : "Confirmed")
                .SetProperty(row => row.CompletedAt, input.Accept ? now : (DateTime?)null)
                .SetProperty(row => row.Version, row => row.Version + 1), ct);
        return Result(changed);
    }

    private async Task NotifyCustomer(Guid id, string kind, CancellationToken ct)
    {
        var booking = await database.Bookings.Where(row => row.Id == id)
            .Select(row => new { row.JobId, row.Job.CustomerId, row.Job.Title }).SingleAsync(ct);
        database.Notifications.Add(new MarketplaceNotification
        {
            AccountId = booking.CustomerId, JobId = booking.JobId, JobTitle = booking.Title,
            Kind = kind, Href = "/marketplace/bookings",
        });
        await database.SaveChangesAsync(ct);
    }

    private IQueryable<MarketplaceBooking> AtVersion(Guid id, int version) =>
        Visible().Where(row => row.Id == id && row.Version == version);

    private IActionResult Result(int changed) => changed == 1 ? NoContent()
        : Conflict(new { message = "This booking changed or the action is unavailable. Refresh to see the current booking." });

    public sealed record RescheduleInput([Range(1, int.MaxValue)] int Version, DateTimeOffset ProposedAt);
    public sealed record VersionInput([Range(1, int.MaxValue)] int Version);
    public sealed record ResponseInput([Range(1, int.MaxValue)] int Version, [Required] bool? Accepted)
    {
        public bool Accept => Accepted == true;
    }

    [HttpGet("awards")]
    public async Task<IActionResult> Awards(CancellationToken ct) => Ok(await database.AwardNotices
        .Where(row => row.AccountId == User.AccountId()).OrderByDescending(row => row.CreatedAt).Take(100)
        .Select(row => new { row.JobId, row.Selected, row.CreatedAt, row.ReadAt }).ToArrayAsync(ct));

    [HttpPost("awards/{id:guid}/read")]
    public async Task<IActionResult> Read(Guid id, CancellationToken ct) =>
        await database.AwardNotices.Where(row => row.AccountId == User.AccountId() && row.JobId == id)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadAt, row => row.ReadAt ?? DateTime.UtcNow), ct) == 1
            ? NoContent() : NotFound();

    private IQueryable<MarketplaceBooking> Visible() =>
        database.Bookings.Where(row => row.Job.CustomerId == User.AccountId() || row.Provider.OwnerId == User.AccountId());

    public sealed record ScheduleInput(DateTimeOffset ProposedAt, DateTimeOffset? ExpectedAt);
    public sealed record DecisionInput(DateTimeOffset ProposedAt);
}

using System.ComponentModel.DataAnnotations;
using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Marketplace.Presentation;

[ApiController, Authorize, Route("api/marketplace/calendar")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CalendarController(MarketplaceDbContext database, BookingCalendar calendar) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var provider = await database.Providers.Where(row => row.OwnerId == User.AccountId())
            .Select(row => (Guid?)row.Id).SingleOrDefaultAsync(ct);
        if (provider is null) return NotFound();
        return new JsonResult(await Describe(provider.Value, ct));
    }

    [HttpGet("booking/{id:guid}")]
    public async Task<IActionResult> ForBooking(Guid id, CancellationToken ct)
    {
        var provider = await database.Bookings.Where(row => row.Id == id &&
            (row.Job.CustomerId == User.AccountId() || row.Provider.OwnerId == User.AccountId()))
            .Select(row => (Guid?)row.ProviderId).SingleOrDefaultAsync(ct);
        return provider is null ? NotFound() : new JsonResult(await Describe(provider.Value, ct));
    }

    [HttpPut]
    public async Task<IActionResult> Save(Input input, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        if (input.Windows.Any(window => window is null || window.StartsAt >= window.EndsAt || window.EndsAt <= now
            || window.EndsAt > now.AddYears(1))) return BadRequest();
        var provider = await database.Providers.Where(row => row.OwnerId == User.AccountId())
            .Select(row => (Guid?)row.Id).SingleOrDefaultAsync(ct);
        if (provider is null) return NotFound();
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        await calendar.LockAsync(provider.Value, ct);
        var row = await database.ProviderCalendars.FindAsync([provider.Value], ct);
        if (input.Enabled)
        {
            if (row is null)
            {
                row = new ProviderCalendar { ProviderId = provider.Value };
                database.ProviderCalendars.Add(row);
            }
            row.DurationMinutes = input.DurationMinutes;
            row.NoticeMinutes = input.NoticeMinutes;
            row.BufferMinutes = input.BufferMinutes;
            row.Opens = input.Windows.Select(window => window.StartsAt.UtcDateTime).ToArray();
            row.Closes = input.Windows.Select(window => window.EndsAt.UtcDateTime).ToArray();
        }
        else if (row is not null) database.ProviderCalendars.Remove(row);
        await database.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private async Task<object?> Describe(Guid id, CancellationToken ct)
    {
        var calendarRow = await database.ProviderCalendars.AsNoTracking().SingleOrDefaultAsync(row => row.ProviderId == id, ct);
        return calendarRow is null ? null : new
        {
            calendarRow.DurationMinutes, calendarRow.NoticeMinutes, calendarRow.BufferMinutes,
            Windows = calendarRow.Opens.Zip(calendarRow.Closes, (start, end) => new { StartsAt = start, EndsAt = end }),
        };
    }

    public sealed record Window(DateTimeOffset StartsAt, DateTimeOffset EndsAt);
    public sealed record Input(bool Enabled, [Range(15, 480)] int DurationMinutes, [Range(0, 10080)] int NoticeMinutes,
        [Range(0, 240)] int BufferMinutes, [Required, MaxLength(90)] Window[] Windows);
}

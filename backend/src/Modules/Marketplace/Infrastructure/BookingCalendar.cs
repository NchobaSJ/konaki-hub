using Konaki.Marketplace.Domain;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Marketplace.Infrastructure;

public sealed class BookingCalendar(MarketplaceDbContext database)
{
    public async Task LockAsync(Guid providerId, CancellationToken ct) =>
        await database.Providers.FromSqlInterpolated(
            $"SELECT * FROM marketplace.providers WHERE \"Id\" = {providerId} FOR UPDATE").AsNoTracking().ToListAsync(ct);

    public async Task<Slot?> CheckAsync(Guid providerId, Guid bookingId, DateTime start, DateTime now, CancellationToken ct)
    {
        var calendar = await database.ProviderCalendars.AsNoTracking().SingleOrDefaultAsync(row => row.ProviderId == providerId, ct);
        var slot = new Slot(calendar?.DurationMinutes ?? 60, calendar?.BufferMinutes ?? 0);
        var end = start.AddMinutes(slot.Duration);
        if (start <= now || (calendar is not null &&
            (start < now.AddMinutes(calendar.NoticeMinutes) ||
             !calendar.Opens.Where((open, index) => open <= start && calendar.Closes[index] >= end).Any()))) return null;
        var blockedUntil = end.AddMinutes(slot.Buffer);
        var conflicts = await database.Bookings.AnyAsync(row => row.ProviderId == providerId && row.Id != bookingId &&
            (row.Status == "Confirmed" || row.Status == "CompletionRequested")
            && row.ProposedAt < blockedUntil
            && row.ProposedAt!.Value.AddMinutes(row.DurationMinutes + row.BufferMinutes) > start, ct);
        return conflicts ? null : slot;
    }

    public async Task QueueRemindersAsync(Guid bookingId, DateTime start, DateTime now, CancellationToken ct)
    {
        var ready = start.AddHours(-24);
        if (ready < now) ready = now;
        foreach (var customer in new[] { true, false })
            await database.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO notifications.booking_reminders ("BookingId", "AppointmentAt", "Customer", "ReadyAt", "Attempts", "Status")
                VALUES ({bookingId}, {start}, {customer}, {ready}, 0, 'Pending')
                ON CONFLICT ("BookingId", "AppointmentAt", "Customer") DO UPDATE
                SET "Status" = 'Pending', "ReadyAt" = EXCLUDED."ReadyAt", "Attempts" = 0
                WHERE booking_reminders."Status" = 'Suppressed'
                """, ct);
    }

    public sealed record Slot(int Duration, int Buffer);
}

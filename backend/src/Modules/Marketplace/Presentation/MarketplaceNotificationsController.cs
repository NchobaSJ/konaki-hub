using Konaki.Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Marketplace.Presentation;

[ApiController, Authorize, Route("api/marketplace/notifications")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MarketplaceNotificationsController(MarketplaceDbContext database) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var notices = database.Notifications.Where(row => row.AccountId == User.AccountId());
        var items = await notices.OrderBy(row => row.ReadAt != null).ThenByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id).Take(30)
            .Select(row => new { row.Id, row.Kind, row.JobTitle, row.Href, row.CreatedAt, row.ReadAt })
            .ToArrayAsync(ct);
        return Ok(new { Items = items, Unread = await notices.CountAsync(row => row.ReadAt == null, ct) });
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> Read(Guid id, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var changed = await database.Notifications.Where(row => row.AccountId == User.AccountId() && row.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadAt, row => row.ReadAt ?? now), ct);
        return changed == 1 ? NoContent() : NotFound();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> ReadAll(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        await database.Notifications.Where(row => row.AccountId == User.AccountId() && row.ReadAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadAt, now), ct);
        return NoContent();
    }
}

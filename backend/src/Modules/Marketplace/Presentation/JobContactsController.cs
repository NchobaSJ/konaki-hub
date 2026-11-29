using Konaki.Marketplace.Application;
using System.Security.Claims;
using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Konaki.Marketplace.Presentation;

public interface IProviderWorkspace
{
    Task<bool> IsSelectedAsync(Guid account, Guid session, CancellationToken ct);
}

[ApiController, Authorize, Route("api/marketplace/jobs/{id:guid}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class JobContactsController(MarketplaceDbContext database, SubscriptionAccess access, BillingCheckout billing,
    IProviderWorkspace workspace, IConfiguration configuration) : ControllerBase
{
    [HttpGet("contact-preferences")]
    public async Task<IActionResult> Preferences(Guid id, CancellationToken ct)
    {
        if (!await database.Jobs.AnyAsync(row => row.Id == id && row.CustomerId == User.AccountId() && row.TargetProviderId == null, ct))
            return NotFound();
        var contact = await database.JobContacts.FindAsync([id], ct);
        return new JsonResult(contact is null ? null : new { phone = contact.Phone, whatsapp = contact.WhatsApp, email = contact.Email, sharePhotos = contact.SharePhotos });
    }

    [HttpPut("contact-preferences")]
    public async Task<IActionResult> Set(Guid id, JobContactInput input, CancellationToken ct)
    {
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var job = await LockJob(id, ct);
        if (job is null || job.CustomerId != User.AccountId() || job.TargetProviderId != null) return NotFound();
        if (job.Status is not ("Open" or "Draft" or "Awarded")) return Conflict();
        var contact = await database.JobContacts.FindAsync([id], ct);
        if (contact is null)
        {
            contact = new JobContact { JobId = id };
            database.JobContacts.Add(contact);
        }
        input.Apply(contact);
        await database.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpGet("contact-reveals")]
    public async Task<IActionResult> Reveals(Guid id, CancellationToken ct)
    {
        if (!await database.Jobs.AnyAsync(row => row.Id == id && row.CustomerId == User.AccountId(), ct)) return NotFound();
        return Ok(await (from item in database.ContactReveals
                         join provider in database.Providers on item.ProviderId equals provider.Id
                         where item.JobId == id
                         orderby item.RevealedAt descending
                         select new { item.ProviderId, provider.Name, item.Methods, item.RevealedAt, item.Blocked })
            .Take(100).ToArrayAsync(ct));
    }

    [HttpPost("contact-reveals/{providerId:guid}/block")]
    public async Task<IActionResult> Block(Guid id, Guid providerId, CancellationToken ct)
    {
        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var job = await LockJob(id, ct);
        if (job is null || job.CustomerId != User.AccountId()) return NotFound();
        var result = await database.ContactReveals.Where(row => row.JobId == id && row.ProviderId == providerId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Blocked, true), ct);
        await tx.CommitAsync(ct);
        return result == 1 ? NoContent() : NotFound();
    }

    [HttpPost("reveal-contact"), EnableRateLimiting("marketplace-contact-reveal")]
    public async Task<IActionResult> Reveal(Guid id, CancellationToken ct)
    {
        var account = User.AccountId()!.Value;
        if (!Guid.TryParse(User.FindFirstValue("sid"), out var session) || !await workspace.IsSelectedAsync(account, session, ct))
            return StatusCode(403, new { message = "Switch to the Provider workspace before requesting contact details." });

        await using var tx = await database.Database.BeginTransactionAsync(ct);
        var job = await LockJob(id, ct);
        if (job is null || job.CustomerId == account || job.TargetProviderId != null) return NotFound();
        var providerId = await database.Providers.Where(row => row.OwnerId == account).Select(row => (Guid?)row.Id).SingleOrDefaultAsync(ct);
        if (providerId is null || await billing.Lock(providerId.Value, account, ct) is not { } provider) return NotFound();
        var now = DateTime.UtcNow;
        var awarded = job.Status == "Awarded" && await database.Quotations.AnyAsync(row => row.JobId == id
            && row.ProviderId == provider.Id && row.Status == "Accepted", ct);
        if (!awarded && (!JobMatching.IsOpen(job, now) || provider.Status != "Published")) return NotFound();
        var term = await access.Active(provider.Id, now).AsNoTracking().SingleOrDefaultAsync(ct);
        if (!awarded && !SubscriptionAccess.Matches(provider, job, term?.Categories ?? [])) return NotFound();

        var contact = await database.JobContacts.AsNoTracking().SingleOrDefaultAsync(row => row.JobId == id, ct);
        if (contact is null || (contact.Phone is null && contact.WhatsApp is null && contact.Email is null))
            return NotFound(new { message = "This customer has chosen to keep their contact details private." });

        var plan = await access.EffectiveAsync(provider.Id, now, ct);
        if (!awarded && !plan.ContactReveal)
        {
            var price = await database.BillingPlans.Where(row => row.ContactReveal && row.Enabled)
                .OrderBy(row => row.MonthlyPrice).Select(row => row.MonthlyPrice).FirstAsync(ct);
            return StatusCode(403, new { code = "SUBSCRIPTION_UPGRADE_REQUIRED", requiredPlan = "Pro", price,
                message = "Upgrade to Pro to reveal the contact methods this customer has agreed to share." });
        }
        var existing = await database.ContactReveals.FindAsync([provider.Id, id], ct);
        var dayLimit = Math.Max(1, configuration.GetValue("Marketplace:ContactRevealDailyLimit", 30));
        if (existing?.Blocked == true) return NotFound();
        if (!awarded && (existing is null || existing.RevealedAt < now.Date) &&
            await database.ContactReveals.CountAsync(row => row.ProviderId == provider.Id && row.RevealedAt >= now.Date, ct) >= dayLimit)
            return StatusCode(429, new { message = "Contact reveal limit reached. Try again tomorrow." });
        if (existing is null)
        {
            existing = new ContactReveal { ProviderId = provider.Id, JobId = id };
            database.ContactReveals.Add(existing);
        }
        existing.RevealedAt = now;
        existing.SessionId = session;
        existing.Methods = string.Join(',', new[] { contact.Phone is null ? null : "phone", contact.WhatsApp is null ? null : "whatsapp",
            contact.Email is null ? null : "email" }.OfType<string>());
        await database.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var result = new Dictionary<string, string>();
        if (contact.Phone is not null) result["phone"] = contact.Phone;
        if (contact.WhatsApp is not null) result["whatsapp"] = contact.WhatsApp;
        if (contact.Email is not null) result["email"] = contact.Email;
        return Ok(result);
    }

    private async Task<CustomerJob?> LockJob(Guid id, CancellationToken ct) =>
        (await database.Jobs.FromSqlInterpolated($"SELECT * FROM marketplace.jobs WHERE \"Id\" = {id} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault();

}

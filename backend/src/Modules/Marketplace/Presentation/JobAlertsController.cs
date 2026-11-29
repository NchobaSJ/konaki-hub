using Konaki.Marketplace.Application;
using Konaki.Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Marketplace.Presentation;

[ApiController, Authorize, Route("api/marketplace/alerts")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class JobAlertsController(MarketplaceDbContext database) : ControllerBase
{
    [HttpGet("preferences")]
    public async Task<IActionResult> Preferences(CancellationToken ct)
    {
        var preferences = await database.Providers.Where(row => row.OwnerId == User.AccountId())
            .Select(row => new { Email = row.MatchingEmail, InApp = row.MatchingInApp }).SingleOrDefaultAsync(ct);
        return new JsonResult(preferences);
    }

    [HttpPut("preferences")]
    public async Task<IActionResult> Update(PreferencesInput input, CancellationToken ct)
    {
        var changed = await database.Providers.Where(row => row.OwnerId == User.AccountId())
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.MatchingEmail, input.Email)
                .SetProperty(row => row.MatchingInApp, input.InApp), ct);
        return changed == 1 ? NoContent() : NotFound();
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await database.JobMatches
        .Where(row => row.Provider.OwnerId == User.AccountId() && row.InApp && row.Provider.MatchingInApp)
        .OrderByDescending(row => row.CreatedAt).ThenBy(row => row.JobId).Take(100)
        .Select(row => new { row.JobId, row.Job.Title, row.Job.Category, row.Job.District, row.Job.Budget, row.CreatedAt, row.ReadAt })
        .ToArrayAsync(ct));

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> Read(Guid id, CancellationToken ct)
    {
        var changed = await database.JobMatches.Where(row => row.JobId == id && row.Provider.OwnerId == User.AccountId()
                && row.InApp && row.Provider.MatchingInApp)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadAt, row => row.ReadAt ?? DateTime.UtcNow), ct);
        return changed == 1 ? NoContent() : NotFound();
    }

    [HttpGet("opportunities/{id:guid}")]
    public async Task<IActionResult> Opportunity(Guid id, CancellationToken ct)
    {
        var account = User.AccountId()!.Value;
        var now = DateTime.UtcNow;
        var job = await database.Jobs.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (job is null || !JobMatching.IsOpen(job, now)) return NotFound();
        var candidate = await JobMatching.Candidates(database, job, now).SingleOrDefaultAsync(row => row.OwnerId == account, ct);
        if (candidate is null || !await database.JobMatches.AnyAsync(row => row.JobId == id
            && row.ProviderId == candidate.ProviderId
            && ((candidate.InApp && row.InApp) || (candidate.Email && row.EmailStatus == "Sent")), ct)) return NotFound();
        return Ok(new AnonymousJob(job.Id, job.Title, job.Description, job.District, job.Category,
            job.Budget, job.Deadline, job.Status, "Konaki customer"));
    }

    public sealed record PreferencesInput(bool Email, bool InApp);
}

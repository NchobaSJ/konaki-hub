using System.ComponentModel.DataAnnotations;
using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Konaki.Marketplace.Presentation;

[ApiController, Route("api/marketplace")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VerificationController(MarketplaceDbContext database, IObjectStorage objects,
    PhotoProcessor processor, ILogger<VerificationController> logger) : ControllerBase
{
    private const string ReviewPolicy = "marketplace.verification.review";

    [Authorize, HttpGet("providers/{id:guid}/verification")]
    public async Task<IActionResult> History(Guid id, CancellationToken ct)
    {
        if (!await database.Providers.AnyAsync(row => row.Id == id && row.OwnerId == User.AccountId(), ct)) return NotFound();
        return Ok((await database.Verifications.Where(row => row.ProviderId == id)
            .OrderByDescending(row => row.SubmittedAt).Take(30).ToArrayAsync(ct)).Select(View));
    }

    [Authorize, HttpPost("providers/{id:guid}/verification")]
    [RequestSizeLimit(PhotoProcessor.RequestBytes), RequestFormLimits(MultipartBodyLengthLimit = PhotoProcessor.RequestBytes)]
    public async Task<IActionResult> Submit(Guid id, [FromForm] string kind, IFormFile file, CancellationToken ct)
    {
        if (kind is not ("Business registration" or "Qualification" or "Trade certificate" or "Licence"))
            return BadRequest(new { message = "Choose a recognised evidence type." });
        if (file.Length is <= 0 or > PhotoProcessor.MaxBytes) return BadRequest(new { message = "Select an image up to 10 MB." });
        var owner = User.AccountId()!.Value;
        if (!await database.Providers.AnyAsync(row => row.Id == id && row.OwnerId == owner, ct)) return NotFound();
        if (await database.Verifications.AnyAsync(row => row.ProviderId == id && row.Status == "Pending", ct))
            return Conflict(new { message = "An application is already awaiting review." });
        byte[] evidence;
        try
        {
            using var source = file.OpenReadStream();
            (evidence, _) = await processor.ProcessAsync(source, file.ContentType, ct);
        }
        catch (InvalidDataException error) { return BadRequest(new { message = error.Message }); }
        await using var transaction = await database.Database.BeginTransactionAsync(ct);
        var profile = (await database.Providers.FromSqlInterpolated(
            $"SELECT * FROM marketplace.providers WHERE \"Id\" = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if (profile is null || profile.OwnerId != owner) return NotFound();
        if (await database.Verifications.AnyAsync(row => row.ProviderId == id && row.Status == "Pending", ct))
            return Conflict(new { message = "An application is already awaiting review." });
        var applicationId = Guid.NewGuid();
        var application = new ProviderVerification
        {
            Id = applicationId, ProviderId = id, OwnerId = owner, ObjectKey = $"{applicationId:N}-full.webp",
            Kind = kind, SubmittedAt = DateTime.UtcNow,
        };
        try
        {
            await objects.WriteAsync(application.ObjectKey, evidence, ct);
            database.Verifications.Add(application);
            await database.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error)
        {
            try { await objects.RemoveAsync(application.ObjectKey, CancellationToken.None); }
            catch (IOException) { logger.LogWarning("Verification evidence {VerificationId} needs storage cleanup.", application.Id); }
            if (error.InnerException is Npgsql.PostgresException { SqlState: "23505" }) return Conflict();
            throw;
        }
        await transaction.CommitAsync(CancellationToken.None);
        return StatusCode(201, View(application));
    }

    [Authorize(Policy = ReviewPolicy), HttpGet("verification/queue")]
    public async Task<IActionResult> Queue(string? search, string? kind, int? page, CancellationToken ct)
    {
        var query = from request in database.Verifications
                    join provider in database.Providers on request.ProviderId equals provider.Id
                    where request.Status == "Pending" && request.OwnerId != User.AccountId()
                    select new { request.Id, request.Kind, request.SubmittedAt, provider.Name, provider.District };
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(row => row.Name.ToLower().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(kind)) query = query.Where(row => row.Kind == kind);
        var ordered = query.OrderBy(row => row.SubmittedAt).ThenBy(row => row.Id);
        if (page is null) return Ok(await ordered.Take(100).ToArrayAsync(ct));
        var total = await query.CountAsync(ct);
        var items = await ordered.Skip((Math.Clamp(page.Value, 1, 1000000) - 1) * 20).Take(20).ToArrayAsync(ct);
        return Ok(new { Items = items, Total = total });
    }

    [Authorize(Policy = ReviewPolicy), HttpGet("verification/{id:guid}/evidence")]
    public async Task<IActionResult> Evidence(Guid id, CancellationToken ct)
    {
        var key = await database.Verifications.Where(row => row.Id == id && row.Status == "Pending" && row.OwnerId != User.AccountId())
            .Select(row => row.ObjectKey).SingleOrDefaultAsync(ct);
        if (key is null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        try { return File(objects.Open(key), "image/webp"); }
        catch (FileNotFoundException) { return NotFound(); }
        catch (DirectoryNotFoundException) { return NotFound(); }
    }

    [Authorize(Policy = ReviewPolicy), HttpPost("verification/{id:guid}/decision")]
    public async Task<IActionResult> Decide(Guid id, Decision input, CancellationToken ct)
    {
        if (input.Outcome is not ("Approved" or "Rejected" or "MoreInformation")) return BadRequest();
        var reviewer = User.AccountId();
        var now = DateTime.UtcNow;
        await using var transaction = await database.Database.BeginTransactionAsync(ct);
        var pending = database.Verifications.Where(row => row.Id == id && row.Status == "Pending" && row.OwnerId != reviewer);
        var provider = await pending.Select(row => (Guid?)row.ProviderId).SingleOrDefaultAsync(ct);
        if (provider is null) return NotFound();
        if (await pending.ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, input.Outcome)
                .SetProperty(row => row.Reason, input.Reason.Trim()).SetProperty(row => row.ReviewerId, reviewer)
                .SetProperty(row => row.ReviewedAt, now), ct) != 1) return Conflict();
        await database.Providers.Where(row => row.Id == provider)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.IsVerified, input.Outcome == "Approved"), ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    [Authorize, HttpPost("verification/{id:guid}/read")]
    public async Task<IActionResult> Read(Guid id, CancellationToken ct) =>
        await database.Verifications.Where(row => row.Id == id && row.OwnerId == User.AccountId() && row.ReviewedAt != null)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadAt, DateTime.UtcNow), ct) == 1 ? NoContent() : NotFound();

    private static object View(ProviderVerification request) => new
    {
        request.Id, request.Kind, request.Status, request.SubmittedAt, request.Reason, request.ReviewedAt, request.ReadAt,
    };

    public sealed record Decision([Required] string Outcome, [Required, StringLength(800)] string Reason);
}

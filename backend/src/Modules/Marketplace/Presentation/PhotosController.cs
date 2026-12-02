using System.Security.Cryptography;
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
public sealed class PhotosController(MarketplaceDbContext database, IObjectStorage objects, SubscriptionAccess access,
    PhotoProcessor processor, ILogger<PhotosController> logger) : ControllerBase
{
    [Authorize, HttpPost("providers/{id:guid}/photos")]
    [RequestSizeLimit(PhotoProcessor.RequestBytes), RequestFormLimits(MultipartBodyLengthLimit = PhotoProcessor.RequestBytes)]
    public Task<IActionResult> UploadProvider(Guid id, [FromForm] string purpose, IFormFile file, CancellationToken ct) =>
        purpose is "profile" or "cover" or "portfolio"
            ? Upload(id, purpose, file, ct)
            : Task.FromResult<IActionResult>(BadRequest(new { message = "Choose a profile, cover or portfolio image." }));

    [Authorize, HttpPost("jobs/{id:guid}/images")]
    [RequestSizeLimit(PhotoProcessor.RequestBytes), RequestFormLimits(MultipartBodyLengthLimit = PhotoProcessor.RequestBytes)]
    public Task<IActionResult> UploadJob(Guid id, IFormFile file, CancellationToken ct) => Upload(id, "job", file, ct);

    private async Task<IActionResult> Upload(Guid parent, string purpose, IFormFile file, CancellationToken ct)
    {
        if (file.Length is <= 0 or > PhotoProcessor.MaxBytes)
            return BadRequest(new { message = "Select an image up to 10 MB." });

        var owner = User.AccountId()!.Value;
        var isJob = purpose == "job";
        if (isJob
            ? !await database.Jobs.AnyAsync(row => row.Id == parent && row.CustomerId == owner && row.Status == "Draft", ct)
            : !await database.Providers.AnyAsync(row => row.Id == parent && row.OwnerId == owner, ct))
            return NotFound();

        (byte[] Full, byte[] Thumbnail) content;
        try
        {
            await using var read = file.OpenReadStream();
            content = await processor.ProcessAsync(read, file.ContentType, ct);
        }
        catch (InvalidDataException error) { return BadRequest(new { message = error.Message }); }

        await using var transaction = await database.Database.BeginTransactionAsync(ct);
        if (isJob)
        {
            var job = (await database.Jobs.FromSqlInterpolated(
                $"SELECT * FROM marketplace.jobs WHERE \"Id\" = {parent} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
            if (job is null || job.CustomerId != owner || job.Status != "Draft") return NotFound();
        }
        else
        {
            var profile = (await database.Providers.FromSqlInterpolated(
                $"SELECT * FROM marketplace.providers WHERE \"Id\" = {parent} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
            if (profile is null || profile.OwnerId != owner) return NotFound();
        }
        var active = database.Photos.Where(row => row.DeletedAt == null && row.Purpose == purpose
            && (isJob ? row.JobId == parent : row.ProviderId == parent));
        var limit = purpose is "profile" or "cover" ? 1 : purpose == "portfolio"
            ? (await access.EffectiveAsync(parent, DateTime.UtcNow, ct)).PortfolioLimit : 10;
        if (await active.CountAsync(ct) >= limit)
            return Conflict(new { message = $"Remove an existing {purpose} image before uploading another. Limit: {limit}." });

        var id = Guid.NewGuid();
        var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
        var photo = new MarketplacePhoto
        {
            Id = id, OwnerId = owner, ProviderId = isJob ? null : parent, JobId = isJob ? parent : null,
            Purpose = purpose, OriginalName = name[..Math.Min(name.Length, 255)],
            ObjectKey = $"{id:N}-full.webp", ThumbnailKey = $"{id:N}-thumb.webp",
            Bytes = content.Full.LongLength, Checksum = Convert.ToHexString(SHA256.HashData(content.Full)),
            CreatedAt = DateTime.UtcNow, Status = isJob ? "Private" : "PendingReview",
        };
        try
        {
            await objects.WriteAsync(photo.ObjectKey, content.Full, ct);
            await objects.WriteAsync(photo.ThumbnailKey, content.Thumbnail, ct);
            database.Photos.Add(photo);
            await database.SaveChangesAsync(ct);
        }
        catch
        {
            await RemoveObjects(photo);
            throw;
        }
        await transaction.CommitAsync(CancellationToken.None);
        return StatusCode(201, Describe(photo));
    }

    [Authorize, HttpGet("providers/{id:guid}/photos/manage")]
    public async Task<IActionResult> ProviderPhotos(Guid id, CancellationToken ct) =>
        Ok((await database.Photos.Where(row => row.ProviderId == id && row.OwnerId == User.AccountId()
            && row.DeletedAt == null).OrderBy(row => row.CreatedAt).ToArrayAsync(ct)).Select(Describe));

    [Authorize, HttpGet("jobs/{id:guid}/images")]
    public async Task<IActionResult> JobPhotos(Guid id, CancellationToken ct) =>
        Ok((await database.Photos.Where(row => row.JobId == id && row.OwnerId == User.AccountId()
            && row.DeletedAt == null).OrderBy(row => row.CreatedAt).ToArrayAsync(ct)).Select(Describe));

    [AllowAnonymous, HttpGet("providers/{id:guid}/photos")]
    public async Task<IActionResult> PublicPhotos(Guid id, CancellationToken ct) =>
        Ok(await PublicQuery().Where(row => row.ProviderId == id).OrderBy(row => row.CreatedAt)
            .Select(row => new { row.Id, row.Purpose }).ToArrayAsync(ct));

    [Authorize(Policy = "marketplace.media.review"), HttpGet("photos/review-queue")]
    public async Task<IActionResult> ReviewQueue(CancellationToken ct) =>
        Ok((await database.Photos.Where(row => row.ProviderId != null && row.Status == "PendingReview" && row.DeletedAt == null)
            .OrderBy(row => row.CreatedAt).Take(100).ToArrayAsync(ct)).Select(Describe));

    [Authorize(Policy = "marketplace.media.review"), HttpGet("providers/{id:guid}/photos/review")]
    public async Task<IActionResult> ReviewProviderPhotos(Guid id, CancellationToken ct) =>
        Ok((await database.Photos.AsNoTracking().Where(row => row.ProviderId == id && row.DeletedAt == null)
            .OrderBy(row => row.Status != "PendingReview").ThenBy(row => row.CreatedAt).ThenBy(row => row.Id)
            .ToArrayAsync(ct)).Select(Describe));

    [Authorize(Policy = "marketplace.media.review"), HttpPost("photos/{id:guid}/approve")]
    public Task<IActionResult> Approve(Guid id, CancellationToken ct) => Review(id, "Approved", ct);

    [Authorize(Policy = "marketplace.media.review"), HttpPost("photos/{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id, CancellationToken ct) => Review(id, "Rejected", ct);

    private async Task<IActionResult> Review(Guid id, string status, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var count = await database.Photos.Where(row => row.Id == id && row.DeletedAt == null
                && row.ProviderId != null && row.Status == "PendingReview")
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, status)
                .SetProperty(row => row.ReviewedAt, now).SetProperty(row => row.ReviewedBy, User.AccountId()), ct);
        return count == 1 ? NoContent() : NotFound();
    }

    [AllowAnonymous, HttpGet("photos/{id:guid}/public")]
    public async Task<IActionResult> Public(Guid id, bool thumbnail, CancellationToken ct) =>
        Read(await PublicQuery().SingleOrDefaultAsync(row => row.Id == id, ct), thumbnail);

    [Authorize, HttpGet("photos/{id:guid}/private")]
    public async Task<IActionResult> Private(Guid id, bool thumbnail, CancellationToken ct) =>
        Read(await database.Photos.SingleOrDefaultAsync(row => row.Id == id && row.OwnerId == User.AccountId()
            && row.DeletedAt == null, ct), thumbnail);

    [Authorize(Policy = "marketplace.media.review"), HttpGet("photos/{id:guid}/review")]
    public async Task<IActionResult> ReviewImage(Guid id, bool thumbnail, CancellationToken ct) =>
        Read(await database.Photos.SingleOrDefaultAsync(row => row.Id == id && row.ProviderId != null
            && row.DeletedAt == null, ct), thumbnail);

    [Authorize, HttpDelete("photos/{id:guid}")]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        var query = database.Photos.Where(row => row.Id == id && row.OwnerId == User.AccountId() && row.DeletedAt == null);
        var photo = await query.AsNoTracking().SingleOrDefaultAsync(ct);
        if (photo is null || await query.ExecuteUpdateAsync(update => update.SetProperty(row => row.DeletedAt, DateTime.UtcNow), ct) != 1)
            return NotFound();
        await RemoveObjects(photo);
        return NoContent();
    }

    [Authorize, HttpGet("jobs/{id:guid}/opportunity-photos")]
    public async Task<IActionResult> OpportunityPhotos(Guid id, CancellationToken ct)
    {
        if (!await CanViewOpportunityPhotos(id, ct)) return NotFound();
        return Ok(await database.Photos.Where(row => row.JobId == id && row.Purpose == "job" && row.DeletedAt == null)
            .OrderBy(row => row.CreatedAt).Select(row => new { row.Id }).ToArrayAsync(ct));
    }

    [Authorize, HttpGet("jobs/{id:guid}/opportunity-photos/{photoId:guid}")]
    public async Task<IActionResult> OpportunityPhoto(Guid id, Guid photoId, bool thumbnail, CancellationToken ct)
    {
        if (!await CanViewOpportunityPhotos(id, ct)) return NotFound();
        return Read(await database.Photos.SingleOrDefaultAsync(row => row.Id == photoId && row.JobId == id
            && row.Purpose == "job" && row.DeletedAt == null, ct), thumbnail);
    }

    private async Task<bool> CanViewOpportunityPhotos(Guid id, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var job = await database.Jobs.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (job is null || !JobMatching.IsOpen(job, now)
            || !await database.JobContacts.AnyAsync(row => row.JobId == id && row.SharePhotos, ct)) return false;
        var provider = await database.Providers.AsNoTracking().SingleOrDefaultAsync(row => row.OwnerId == User.AccountId()
            && row.Status == "Published", ct);
        if (provider is null || provider.OwnerId == job.CustomerId) return false;
        var term = await access.Active(provider.Id, now).AsNoTracking().SingleOrDefaultAsync(ct);
        return SubscriptionAccess.Matches(provider, job, term?.Categories ?? []);
    }

    [Authorize, HttpPut("photos/{id:guid}/portfolio-priority")]
    public async Task<IActionResult> Priority(Guid id, PortfolioPriority input, CancellationToken ct)
    {
        var changed = await database.Photos.Where(row => row.Id == id && row.OwnerId == User.AccountId()
            && row.Purpose == "portfolio" && row.Status == "Approved" && row.DeletedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.PortfolioPriority, input.Prioritised), ct);
        return changed == 1 ? NoContent() : NotFound();
    }

    public sealed record PortfolioPriority(bool Prioritised);

    private IQueryable<MarketplacePhoto> PublicQuery() =>
        from photo in access.VisiblePortfolio(database.Photos.AsNoTracking())
        join provider in database.Providers on photo.ProviderId equals provider.Id
        where photo.DeletedAt == null && photo.Status == "Approved" && provider.Status == "Published"
        select photo;

    private IActionResult Read(MarketplacePhoto? photo, bool thumbnail)
    {
        if (photo is null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        try { return File(objects.Open(thumbnail ? photo.ThumbnailKey : photo.ObjectKey), photo.ContentType); }
        catch (FileNotFoundException) { return NotFound(); }
        catch (DirectoryNotFoundException) { return NotFound(); }
    }

    private async Task RemoveObjects(MarketplacePhoto photo)
    {
        foreach (var key in new[] { photo.ObjectKey, photo.ThumbnailKey })
        {
            try { await objects.RemoveAsync(key, CancellationToken.None); }
            catch (IOException) { logger.LogWarning("Marketplace photo {PhotoId} needs storage cleanup.", photo.Id); }
            catch (UnauthorizedAccessException) { logger.LogWarning("Marketplace photo {PhotoId} needs storage cleanup.", photo.Id); }
        }
    }

    private static object Describe(MarketplacePhoto photo) => new
    {
        photo.Id, photo.ProviderId, photo.JobId, photo.Purpose, photo.PortfolioPriority, photo.Status, photo.CreatedAt,
    };
}

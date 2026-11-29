using System.ComponentModel.DataAnnotations;
using Konaki.Marketplace.Application;
using Konaki.Marketplace.Domain;
using Konaki.Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Marketplace.Presentation;

[ApiController, Route("api/marketplace")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookingReviewsController(MarketplaceDbContext database) : ControllerBase
{
    [Authorize, HttpPost("bookings/{id:guid}/review")]
    public async Task<IActionResult> Create(Guid id, ReviewInput input, CancellationToken ct)
    {
        if (MarketplaceCatalogue.ContainsContact(input.Comment)) return BadRequest(new { message = "Leave contact details out of the review." });
        var account = User.AccountId();
        if (!await database.Bookings.AnyAsync(row => row.Id == id && row.Status == "Completed"
            && row.Job.CustomerId == account && row.Provider.OwnerId != account, ct)) return NotFound();
        var now = DateTime.UtcNow;
        var comment = input.Comment.Trim();
        var changed = await database.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO marketplace.booking_reviews ("BookingId", "Rating", "Comment", "CreatedAt")
            VALUES ({id}, {input.Rating}, {comment}, {now})
            ON CONFLICT ("BookingId") DO NOTHING
            """, ct);
        return changed == 1 ? StatusCode(201) : Conflict();
    }

    [Authorize, HttpPost("reviews/{id:guid}/response")]
    public async Task<IActionResult> Respond(Guid id, ResponseInput input, CancellationToken ct)
    {
        if (MarketplaceCatalogue.ContainsContact(input.Response)) return BadRequest(new { message = "Leave contact details out of the response." });
        var changed = await database.BookingReviews.Where(row => row.BookingId == id && row.Booking.Provider.OwnerId == User.AccountId()
            && row.Response == null).ExecuteUpdateAsync(update => update.SetProperty(row => row.Response, input.Response.Trim()), ct);
        return changed == 1 ? NoContent() : NotFound();
    }

    [AllowAnonymous, HttpGet("providers/{id:guid}/reviews")]
    public async Task<IActionResult> List(Guid id, int page = 1, CancellationToken ct = default)
    {
        var query = database.BookingReviews.Where(row => row.Booking.ProviderId == id && row.Booking.Provider.Status == "Published");
        var summary = await query.GroupBy(row => row.Booking.ProviderId)
            .Select(group => new { Count = group.Count(), Average = group.Average(row => (double)row.Rating) })
            .SingleOrDefaultAsync(ct);
        var reviews = await query.OrderByDescending(row => row.CreatedAt).ThenBy(row => row.BookingId)
            .Skip((Math.Clamp(page, 1, 10000) - 1) * 20).Take(20)
            .Select(row => new { row.Rating, row.Comment, row.Response, row.CreatedAt, Author = "Konaki customer" }).ToArrayAsync(ct);
        return Ok(new { Count = summary?.Count ?? 0, Average = summary?.Average, Reviews = reviews });
    }

    public sealed record ReviewInput([Range(1, 5)] int Rating, [Required, StringLength(1000)] string Comment);
    public sealed record ResponseInput([Required, StringLength(1000)] string Response);
}

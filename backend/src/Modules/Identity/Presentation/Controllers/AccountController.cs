using Konaki.Identity.Application.DTOs;
using Konaki.Identity.Domain.Entities;
using Konaki.Identity.Infrastructure.Authentication;
using Konaki.Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Identity.Presentation.Controllers;

[ApiController]
[Route("api/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountController(SessionService sessions, UserManager<ApplicationUser> users,
    KonakiIdentityDbContext database, AccessPermissions permissions, PasswordRecovery passwords) : ControllerBase
{
    [AllowAnonymous, EnableRateLimiting("login"), HttpPost("login")]
    [ProducesResponseType<TokenResponse>(200)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var agent = Request.Headers.UserAgent.ToString();
        var browser = agent.Contains("Firefox") ? "Firefox" : agent.Contains("Edg/") ? "Edge"
            : agent.Contains("Chrome") ? "Chrome" : agent.Contains("Safari") ? "Safari" : "API client";
        var platform = agent.Contains("Android") ? "Android" : agent.Contains("iPhone") ? "iPhone"
            : agent.Contains("Windows") ? "Windows" : agent.Contains("Macintosh") ? "macOS"
            : agent.Contains("Linux") ? "Linux" : null;
        var (tokens, error) = await sessions.LoginAsync(request, platform is null ? browser : $"{browser} on {platform}");
        return error is null ? Ok(tokens) : error.Code == "invalid_credentials"
            ? Unauthorized(error) : StatusCode(403, error);
    }

    [AllowAnonymous, EnableRateLimiting("authentication-refresh"), HttpPost("refresh")]
    [ProducesResponseType<TokenResponse>(200)]
    public async Task<IActionResult> Refresh(RefreshRequest request) =>
        await sessions.RefreshAsync(request.RefreshToken) is { } tokens
            ? Ok(tokens) : Unauthorized(new AccountError("invalid_session", "Sign in again to continue."));

    [Authorize(Policy = "identity.profile.read.self"), HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var user = await users.FindByIdAsync(User.UserId().ToString());
        return user is null ? NotFound() : Ok(await Profile(user));
    }

    [Authorize(Policy = "identity.profile.update.self"), HttpPatch("me")]
    public async Task<IActionResult> Update(ProfileRequest request)
    {
        await using var transaction = await sessions.LockAsync(User.UserId());
        var user = await users.FindByIdAsync(User.UserId().ToString());
        if (user is null || !SessionService.Eligible(user)) return Unauthorized();
        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        if (user.PhoneNumber != request.PhoneNumber)
        {
            user.PhoneNumber = request.PhoneNumber;
            user.PhoneNumberConfirmed = false;
        }
        user.UpdatedAt = DateTime.UtcNow;
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded) return Conflict(new AccountError("profile_conflict", "The profile could not be updated."));
        await transaction.CommitAsync();
        return Ok(await Profile(user));
    }

    [Authorize(Policy = "identity.sessions.read.self"), HttpGet("sessions")]
    public async Task<IActionResult> Sessions()
    {
        var owner = User.UserId();
        var current = User.SessionId();
        var now = DateTime.UtcNow;
        return Ok(await database.AccessSessions.Where(session => session.UserId == owner
            && session.RevokedAt == null && session.ExpiresAt > now)
            .OrderByDescending(session => session.LastUsedAt).Select(session => new
            {
                session.Id, session.DeviceName, session.CreatedAt, session.LastUsedAt, session.ExpiresAt,
                IsCurrent = session.Id == current,
            }).ToArrayAsync());
    }

    [Authorize(Policy = "identity.sessions.revoke.self"), HttpPost("logout")]
    public Task<IActionResult> Logout() => Revoke(User.SessionId(), "logout");

    [Authorize(Policy = "identity.sessions.revoke.self"), HttpPost("logout-all")]
    public Task<IActionResult> LogoutAll() => Revoke(null, "logout_all");

    [Authorize(Policy = "identity.sessions.revoke.self"), HttpDelete("sessions/{sessionId:guid}")]
    public Task<IActionResult> RevokeSession(Guid sessionId) => Revoke(sessionId, "session_revoked");

    private async Task<IActionResult> Revoke(Guid? id, string reason)
    {
        var owner = User.UserId();
        await using var transaction = await sessions.LockAsync(owner);
        var count = await sessions.RevokeAsync(owner, id, reason);
        if (count == 0 && id is not null && reason == "session_revoked") return NotFound();
        sessions.Audit(reason, "succeeded", owner, User.SessionId(), id);
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        return NoContent();
    }

    [Authorize(Policy = "identity.password.change.self"), EnableRateLimiting("login"), HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var result = await passwords.ChangeAsync(User.UserId(), User.SessionId(), request);
        return result.Succeeded ? NoContent() : BadRequest(new { message = "Password could not be changed.", errors = result.Errors });
    }

    [AllowAnonymous, EnableRateLimiting("password-recovery"), HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request)
    {
        await passwords.ForgotAsync(request.Email, HttpContext.RequestAborted);
        return Ok(new VerificationMessage("If an eligible account exists, password reset instructions will be sent."));
    }

    [AllowAnonymous, EnableRateLimiting("password-recovery"), HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        var result = await passwords.ResetAsync(request);
        return result.Succeeded ? NoContent() : BadRequest(new { message = "Password could not be reset.", errors = result.Errors });
    }

    private async Task<object> Profile(ApplicationUser user)
    {
        var (roles, keys) = await permissions.GetAsync(user.Id);
        return new
        {
            user.Id, user.FirstName, user.LastName, user.Email, user.EmailConfirmed, user.PhoneNumber,
            Status = user.Status.ToString(), Roles = roles, Permissions = keys, user.CreatedAt, user.LastLoginAt,
        };
    }
}

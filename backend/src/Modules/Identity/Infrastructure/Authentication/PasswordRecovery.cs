using System.Text;
using System.Text.Encodings.Web;
using Konaki.Identity.Application.DTOs;
using Konaki.Identity.Application.Services;
using Konaki.Identity.Domain.Entities;
using Konaki.Identity.Infrastructure.Persistence;
using Konaki.Shared.Abstractions.Email;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Konaki.Identity.Infrastructure.Authentication;

public sealed class PasswordResetOptions : DataProtectionTokenProviderOptions
{
    public const string Provider = "KonakiPasswordReset";
    public PasswordResetOptions() => Name = Provider;
}

public sealed class PasswordResetTokenProvider(IDataProtectionProvider protection, IOptions<PasswordResetOptions> options,
    ILogger<DataProtectorTokenProvider<ApplicationUser>> logger)
    : DataProtectorTokenProvider<ApplicationUser>(protection, options, logger);

public sealed class PasswordRecovery(UserManager<ApplicationUser> users, SessionService sessions,
    KonakiIdentityDbContext database, IEmailService mail, IOptions<VerificationLinkOptions> links,
    IOptions<PasswordResetOptions> options, VerificationResendLimiter limiter, ILogger<PasswordRecovery> logger)
{
    public async Task ForgotAsync(string email, CancellationToken cancellation)
    {
        email = email.Trim();
        if (!limiter.TryAcquire("password-reset:" + users.NormalizeEmail(email))) return;
        var user = await users.FindByEmailAsync(email);
        if (user is null || !SessionService.Eligible(user)) return;

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var url = QueryHelpers.AddQueryString(links.Value.FrontendBaseUrl.TrimEnd('/') + "/reset-password",
            new Dictionary<string, string?> {
                ["userId"] = user.Id.ToString(),
                ["token"] = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token)),
            });
        var minutes = options.Value.TokenLifespan.TotalMinutes;
        await SendAsync(user, "Reset your Konaki password", "Reset your password",
            $"Use the link to reset your password. The link expires in {minutes:G} minutes. If you did not request it, you can ignore this email.",
            url, cancellation);
    }

    public Task<IdentityResult> ChangeAsync(Guid userId, Guid sessionId, ChangePasswordRequest request) =>
        UpdatePassword(userId, sessionId, "password_changed",
            user => users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword));

    public Task<IdentityResult> ResetAsync(ResetPasswordRequest request)
    {
        if (request.UserId == Guid.Empty) return Task.FromResult(Invalid());
        string token;
        try
        {
            token = new UTF8Encoding(false, true).GetString(WebEncoders.Base64UrlDecode(request.Token));
        }
        catch (Exception error) when (error is ArgumentException or FormatException)
        {
            return Task.FromResult(Invalid());
        }
        return UpdatePassword(request.UserId, null, "password_reset",
            user => users.ResetPasswordAsync(user, token, request.NewPassword));
    }

    private async Task<IdentityResult> UpdatePassword(Guid userId, Guid? sessionId, string type,
        Func<ApplicationUser, Task<IdentityResult>> update)
    {
        await using var transaction = await sessions.LockAsync(userId);
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || !SessionService.Eligible(user)) return Invalid();
        var result = await update(user);
        if (!result.Succeeded) return result;
        await sessions.RevokeAsync(userId, null, type);
        sessions.Audit(type, "succeeded", userId, sessionId);
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        await SendAsync(user, "Your Konaki password changed", "Your password changed",
            "Your Konaki password was updated and existing sessions were signed out. If you did not make this change, contact Konaki support.",
            null, CancellationToken.None);
        return result;
    }

    private async Task SendAsync(ApplicationUser user, string subject, string title, string description,
        string? url, CancellationToken cancellation)
    {
        var encoder = HtmlEncoder.Default;
        var safeUrl = url is null ? null : encoder.Encode(url);
        var action = safeUrl is null ? "" : $"""<p><a style="display:inline-block;border-radius:8px;background:#163e35;color:white;padding:12px 18px;text-decoration:none" href="{safeUrl}">Reset Password</a></p><p style="overflow-wrap:anywhere">{safeUrl}</p>""";
        var text = $"Konaki\n\nHello {user.FirstName},\n\n{description}\n\n{url}";
        var html = $"""<!doctype html><html lang="en"><meta name="viewport" content="width=device-width"><body style="background:#f8fafc;padding:20px;font:16px/1.6 Arial,sans-serif;color:#172033"><section style="max-width:560px;background:white;border-radius:14px;margin:auto;padding:24px"><strong style="color:#163e35">Konaki</strong><h1>{encoder.Encode(title)}</h1><p>Hello {encoder.Encode(user.FirstName)},</p><p>{encoder.Encode(description)}</p>{action}<hr><p>Konaki Account Services</p></section></body></html>""";
        try { await mail.SendAsync(user.Email!, subject, html, cancellation, text); }
        catch (EmailDeliveryException) { logger.LogWarning("Password email could not be delivered for account {UserId}.", user.Id); }
    }

    private static IdentityResult Invalid() => IdentityResult.Failed(
        new IdentityError { Code = "InvalidToken", Description = "This password reset link is invalid or expired." });
}

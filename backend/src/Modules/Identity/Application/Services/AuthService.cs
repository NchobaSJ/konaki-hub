using System.Text;
using Konaki.Identity.Infrastructure.Persistence;
using Konaki.Identity.Application.DTOs;
using Konaki.Identity.Application.Interfaces;
using Konaki.Identity.Domain.Entities;
using Konaki.Identity.Domain.Enums;
using Konaki.Shared.Abstractions.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Konaki.Identity.Application.Services;

public sealed class AuthService(
    UserManager<ApplicationUser> users,
    KonakiIdentityDbContext database,
    IEmailService emailService,
    IOptions<EmailVerificationOptions> verificationOptions,
    IOptions<VerificationLinkOptions> linkOptions,
    VerificationResendLimiter resendLimiter,
    ILogger<AuthService> logger) : IAuthService
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly VerifyEmailResponse Verified = new(
        "Email verified successfully.", true, nameof(AccountStatus.Active));

    public async Task<(IdentityResult Result, RegisterResponse? Response)>
        RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim();

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = email,
            UserName = email,
            EmailConfirmed = false,
            Status = AccountStatus.PendingVerification,
            CreatedAt = DateTime.UtcNow
        };

        IdentityResult result;
        await using (var transaction = await database.Database.BeginTransactionAsync(cancellationToken))
        {
            result = await users.CreateAsync(user, request.Password);
            if (!result.Succeeded) return (result, null);
            result = await users.AddToRoleAsync(user, "User");
            if (!result.Succeeded) return (result, null);
            await transaction.CommitAsync(cancellationToken);
        }

        var sent = await SendVerificationAsync(user, cancellationToken);
        var response = new RegisterResponse(
            user.Id,
            user.FirstName,
            user.LastName,
            user.Email!,
            user.Status.ToString(),
            true,
            sent,
            sent
                ? "Account created. Check your email for a verification link."
                : "Account created, but the verification email could not be sent. Request another link."
        );

        return (result, response);
    }

    public async Task<VerifyEmailResponse?> VerifyEmailAsync(
        VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty || DecodeToken(request.Token) is not { } token)
            return null;

        var user = await users.FindByIdAsync(request.UserId.ToString());
        if (user is null ||
            (user.EmailConfirmed ? user.Status != AccountStatus.Active
                                 : user.Status != AccountStatus.PendingVerification) ||
            !await users.VerifyUserTokenAsync(user, users.Options.Tokens.EmailConfirmationTokenProvider,
                UserManager<ApplicationUser>.ConfirmEmailTokenPurpose, token))
        {
            return null;
        }

        if (user.EmailConfirmed)
            return Verified;

        // ConfirmEmailAsync saves the confirmation flag and these tracked changes in one update.
        // Identity's concurrency stamp guards against simultaneous account state changes.
        user.Status = AccountStatus.Active;
        user.UpdatedAt = DateTime.UtcNow;
        var result = await users.ConfirmEmailAsync(user, token);
        if (result.Succeeded)
            return Verified;

        if (!result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure)))
            return null;

        var current = await users.Users.AsNoTracking().SingleOrDefaultAsync(
            candidate => candidate.Id == request.UserId, cancellationToken);
        return current is { EmailConfirmed: true, Status: AccountStatus.Active } &&
            await users.VerifyUserTokenAsync(current, users.Options.Tokens.EmailConfirmationTokenProvider,
                UserManager<ApplicationUser>.ConfirmEmailTokenPurpose, token)
            ? Verified
            : null;
    }

    public async Task<bool> ResendVerificationAsync(
        ResendVerificationRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim();
        if (!resendLimiter.TryAcquire(users.NormalizeEmail(email)!))
            return false;

        var user = await users.FindByEmailAsync(email);
        if (user is { EmailConfirmed: false, Status: AccountStatus.PendingVerification })
            await SendVerificationAsync(user, cancellationToken);

        return true;
    }

    private async Task<bool> SendVerificationAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        var link = QueryHelpers.AddQueryString(
            linkOptions.Value.FrontendBaseUrl.TrimEnd('/') + "/verify-email",
            new Dictionary<string, string?>
            {
                ["userId"] = user.Id.ToString(),
                ["token"] = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token))
            });
        var (html, text) = VerificationEmailTemplate.Render(
            user.FirstName, link, verificationOptions.Value.EmailVerificationExpiryHours);

        try
        {
            await emailService.SendAsync(user.Email!, VerificationEmailTemplate.Subject, html, cancellationToken, text);
            return true;
        }
        catch (EmailDeliveryException)
        {
            logger.LogWarning("Verification email delivery could not be confirmed for account {UserId}.", user.Id);
            return false;
        }
    }

    private static string? DecodeToken(string token)
    {
        try
        {
            return StrictUtf8.GetString(WebEncoders.Base64UrlDecode(token));
        }
        catch (Exception error) when (error is FormatException or ArgumentException)
        {
            return null;
        }
    }
}

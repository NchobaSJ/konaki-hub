using System.ComponentModel.DataAnnotations;

namespace Konaki.Identity.Application.DTOs;

public sealed record VerifyEmailRequest(
    Guid UserId,
    [Required, StringLength(4096)] string Token);

public sealed record VerifyEmailResponse(
    string Message, bool EmailConfirmed, string Status);

public sealed record ResendVerificationRequest(
    [Required, EmailAddress, StringLength(256)] string Email);

public sealed record VerificationMessage(string Message);

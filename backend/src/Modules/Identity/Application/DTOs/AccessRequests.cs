using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Konaki.Identity.Application.DTOs;

public sealed record LoginRequest([Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(128)] string Password, bool RememberMe = false);
public sealed record RefreshRequest([Required, StringLength(43, MinimumLength = 43)] string RefreshToken);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProfileRequest([Required, StringLength(100)] string FirstName,
    [Required, StringLength(100)] string LastName,
    [RegularExpression(@"^\+[1-9]\d{6,14}$")] string? PhoneNumber);
public sealed record ChangePasswordRequest([Required, StringLength(128)] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 12)] string NewPassword);
public sealed record ForgotPasswordRequest([Required, EmailAddress, StringLength(256)] string Email);
public sealed record ResetPasswordRequest(Guid UserId, [Required, StringLength(4096)] string Token,
    [Required, StringLength(128, MinimumLength = 12)] string NewPassword);
public sealed record WorkspaceRequest([Required, StringLength(32)] string WorkspaceId);
public sealed record WorkspaceDescriptor(string Id, string Type, string Name);
public sealed record AccountError(string Code, string Message);

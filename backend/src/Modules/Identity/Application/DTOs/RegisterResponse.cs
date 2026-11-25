
namespace Konaki.Identity.Application.DTOs;

public record RegisterResponse(
    Guid UserId,
    string FirstName,
    string LastName,
    string Email,
    string Status,
    bool EmailVerificationRequired,
    bool EmailVerificationSent,
    string Message
);

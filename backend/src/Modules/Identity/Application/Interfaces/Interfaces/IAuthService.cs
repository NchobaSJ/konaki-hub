
using Microsoft.AspNetCore.Identity;
using Konaki.Identity.Application.DTOs;

namespace Konaki.Identity.Application.Interfaces;

public interface IAuthService
{
    Task<(IdentityResult Result, RegisterResponse? Response)>
        RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    Task<VerifyEmailResponse?> VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken);

    Task<bool> ResendVerificationAsync(ResendVerificationRequest request, CancellationToken cancellationToken);
}

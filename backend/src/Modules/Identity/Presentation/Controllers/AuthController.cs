
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Konaki.Identity.Application.DTOs;
using Konaki.Identity.Application.Interfaces;

namespace Konaki.Identity.Presentation.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    [ProducesResponseType<RegisterResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [AllowAnonymous]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request, CancellationToken cancellationToken)
    {
        var (result, response) =
            await _authService.RegisterAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                message = "Registration failed.",
                errors = result.Errors.Select(error => new
                {
                    code = error.Code,
                    description = error.Description
                })
            });
        }

        return StatusCode(
            StatusCodes.Status201Created,
            response
        );
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    [ProducesResponseType<VerifyEmailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<VerificationMessage>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyEmail(
        [FromBody] VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        var response = await _authService.VerifyEmailAsync(request, cancellationToken);
        return response is null
            ? BadRequest(new VerificationMessage("This verification link is invalid or expired."))
            : Ok(response);
    }

    [HttpPost("resend-verification")]
    [AllowAnonymous]
    [EnableRateLimiting("verification-resend")]
    [ProducesResponseType<VerificationMessage>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<VerificationMessage>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResendVerification(
        [FromBody] ResendVerificationRequest request, CancellationToken cancellationToken)
    {
        if (!await _authService.ResendVerificationAsync(request, cancellationToken))
            return StatusCode(StatusCodes.Status429TooManyRequests,
                new VerificationMessage("Too many requests. Please try again later."));

        return Ok(new VerificationMessage("If an eligible account exists, a verification email will be sent."));
    }
}

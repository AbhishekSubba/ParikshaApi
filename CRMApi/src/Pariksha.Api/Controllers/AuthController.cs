using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.Http;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

[Route("api/v1/auth")]
public sealed class AuthController : ApiControllerBase
{
    private readonly IAuthService _auth;

    public AuthController(IAuthService auth)
    {
        _auth = auth;
    }

    /// <summary>Signs in with a Google ID token. An email that is not known yet joins as a student.</summary>
    [HttpPost("google")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> SignInWithGoogle([FromBody] GoogleSignInRequest request, CancellationToken cancellationToken) =>
        Respond(await _auth.SignInWithGoogleAsync(request, HttpContext.GetClientInfo(), cancellationToken));

    /// <summary>Swaps a refresh token for a new access token and a new refresh token.</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequest request, CancellationToken cancellationToken) =>
        Respond(await _auth.RefreshAsync(request, HttpContext.GetClientInfo(), cancellationToken));

    /// <summary>Ends the session. Works even when the access token has expired.</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest request, CancellationToken cancellationToken) =>
        RespondNoContent(await _auth.LogoutAsync(request, cancellationToken));

    /// <summary>The signed-in person.</summary>
    [HttpGet("me")]
    [Authorize(Roles = Roles.StaffList + "," + Roles.Student + "," + Roles.Applicant)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken) =>
        Respond(await _auth.GetCurrentUserAsync(cancellationToken));
}

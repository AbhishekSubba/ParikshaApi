using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.Http;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;

namespace Pariksha.Api.Controllers;

[Route("api/v1/auth")]
public sealed class AuthController : ApiControllerBase
{
    private readonly IAuthService _auth;
    private readonly ITenantContext _tenant;

    public AuthController(IAuthService auth, ITenantContext tenant)
    {
        _auth = auth;
        _tenant = tenant;
    }

    /// <summary>Signs in with a Google ID token. The person must already be on an institute's list.</summary>
    [HttpPost("google")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> SignInWithGoogle([FromBody] GoogleSignInRequest request, CancellationToken cancellationToken) =>
        Respond(await _auth.SignInWithGoogleAsync(request, _tenant.Slug, HttpContext.GetClientInfo(), cancellationToken));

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
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken cancellationToken) =>
        Respond(await _auth.GetCurrentUserAsync(cancellationToken));
}

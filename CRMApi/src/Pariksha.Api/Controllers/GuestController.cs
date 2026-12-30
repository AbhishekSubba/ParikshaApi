using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.Http;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;

namespace Pariksha.Api.Controllers;

/// <summary>
/// Taking previous-year papers without signing in. Open to anyone on purpose: the token it gives opens the exam screen and its result for
/// that one visitor, and nothing else.
/// </summary>
[Route("api/v1/guest")]
[AllowAnonymous]
public sealed class GuestController : ApiControllerBase
{
    private readonly IGuestService _guests;

    public GuestController(IGuestService guests)
    {
        _guests = guests;
    }

    /// <summary>Opens or renews the visitor's session. Send the key of the last answer, or nothing the first time.</summary>
    [HttpPost("session")]
    [EnableRateLimiting(RateLimitPolicies.Guest)]
    public async Task<IActionResult> Open([FromBody] GuestSessionRequest request, CancellationToken cancellationToken) =>
        Respond(await _guests.OpenAsync(request, HttpContext.GetClientInfo(), cancellationToken));
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Services;

namespace Pariksha.Api.Controllers;

/// <summary>The public series pages. Send X-Tenant: slug. No sign-in needed. The same routes as the React app's series.api.ts.</summary>
[Route("api/v1/series")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Catalogue)]
public sealed class SeriesController : ApiControllerBase
{
    private readonly ISeriesService _series;

    public SeriesController(ISeriesService series)
    {
        _series = series;
    }

    /// <summary>The published series of the institute.</summary>
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Respond(await _series.ListPublishedAsync(cancellationToken));

    /// <summary>One series with its tests, found by the slug in the public address.</summary>
    [HttpGet("{slug}")]
    public async Task<IActionResult> Get(string slug, CancellationToken cancellationToken) =>
        Respond(await _series.GetBySlugAsync(slug, cancellationToken));

    /// <summary>The price of a series, with a coupon when ?coupon=CODE is given. A bad code answers 422 COUPON_INVALID.</summary>
    [HttpGet("{slug}/quote")]
    [EnableRateLimiting(RateLimitPolicies.Coupon)]
    public async Task<IActionResult> Quote(string slug, [FromQuery] string? coupon, CancellationToken cancellationToken) =>
        Respond(await _series.QuoteAsync(slug, coupon, cancellationToken));
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Services;

namespace Pariksha.Api.Controllers;

/// <summary>The cards on the public pricing page. No sign-in needed. What an Admin hid is not in the answer.</summary>
[Route("api/v1/pricing-plans")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Catalogue)]
public sealed class PricingPlansController : ApiControllerBase
{
    private readonly IPricingPlanService _plans;

    public PricingPlansController(IPricingPlanService plans)
    {
        _plans = plans;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Respond(await _plans.ListPublicAsync(cancellationToken));
}

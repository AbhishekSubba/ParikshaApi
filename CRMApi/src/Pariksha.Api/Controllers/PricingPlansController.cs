using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Catalog;

namespace Pariksha.Api.Controllers;

/// <summary>The plans on the pricing page. They are the same for every institute.</summary>
[Route("api/v1/pricing-plans")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Catalogue)]
public sealed class PricingPlansController : ApiControllerBase
{
    [HttpGet]
    public IActionResult List() => Ok(PricingPlans.All);
}

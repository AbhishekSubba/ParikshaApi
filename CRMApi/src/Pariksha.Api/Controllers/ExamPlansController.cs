using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Services;

namespace Pariksha.Api.Controllers;

/// <summary>The yearly plans on sale and the free tests of each exam. No sign-in needed.</summary>
[Route("api/v1/exam-plans")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Catalogue)]
public sealed class ExamPlansController : ApiControllerBase
{
    private readonly IExamPlanService _plans;

    public ExamPlansController(IExamPlanService plans)
    {
        _plans = plans;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Respond(await _plans.ListPublicAsync(cancellationToken));
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>The admin home and the analytics screen.</summary>
[Route("api/v1/admin")]
[Authorize(Policy = Permissions.PublishTests)]
public sealed class AdminInsightsController : ApiControllerBase
{
    private readonly IInsightsService _insights;

    public AdminInsightsController(IInsightsService insights)
    {
        _insights = insights;
    }

    /// <summary>
    /// The numbers on the admin home, what needs attention and the next tests. Revenue is 0 unless the caller may see
    /// revenue.
    /// </summary>
    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard(CancellationToken cancellationToken) =>
        Respond(await _insights.GetDashboardAsync(cancellationToken));

    /// <summary>The finished tests, to pick one to look at.</summary>
    [HttpGet("analytics/tests")]
    public async Task<IActionResult> ListTests(CancellationToken cancellationToken) =>
        Respond(await _insights.ListAnalyticsTestsAsync(cancellationToken));

    /// <summary>
    /// How a finished test went: averages, score spread, subject averages and the hardest questions. Pass batchId to look
    /// at one batch. 404 TEST_NOT_FOUND or BATCH_NOT_FOUND, 409 TEST_NOT_FINISHED.
    /// </summary>
    [HttpGet("analytics/tests/{testId:guid}")]
    public async Task<IActionResult> GetTest(Guid testId, [FromQuery] Guid? batchId, CancellationToken cancellationToken) =>
        Respond(await _insights.GetTestAnalyticsAsync(testId, batchId, cancellationToken));
}

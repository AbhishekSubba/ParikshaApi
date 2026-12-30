using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>Sitting a test: the instructions, starting, answering and submitting. For students, and for visitors taking previous-year papers.</summary>
[Route("api/v1")]
[Authorize(Roles = Roles.TestTakerList)]
[EnableRateLimiting(RateLimitPolicies.Attempt)]
public sealed class AttemptsController : ApiControllerBase
{
    /// <summary>A save or a submit with every answer of the biggest paper is well under 200 KB. This leaves room and stops abuse.</summary>
    private const int MaxAnswersBodyBytes = 512 * 1024;

    private readonly IAttemptService _attempts;

    public AttemptsController(IAttemptService attempts)
    {
        _attempts = attempts;
    }

    /// <summary>What the instructions screen shows, and whether Start works. 404 for an unknown test or a draft.</summary>
    [HttpGet("tests/{testId:guid}/brief")]
    public async Task<IActionResult> GetBrief(Guid testId, CancellationToken cancellationToken) =>
        Respond(await _attempts.GetBriefAsync(testId, cancellationToken));

    /// <summary>
    /// Starts the clock, or returns the attempt that is running. 403 NOT_OPEN, TEST_CLOSED, NOT_ENTITLED or GUEST_LIMIT_REACHED, 409 ALREADY_SUBMITTED
    /// or TEST_EMPTY.
    /// </summary>
    [HttpPost("tests/{testId:guid}/attempts")]
    public async Task<IActionResult> Start(Guid testId, [FromBody] StartAttemptRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _attempts.StartAsync(testId, request, cancellationToken), response => $"/api/v1/attempts/{response.AttemptId}");

    /// <summary>The paper, the saved answers and the deadline. There is no correct answer in it. 404 ATTEMPT_NOT_FOUND, 409 ATTEMPT_SUBMITTED.</summary>
    [HttpGet("attempts/{attemptId:guid}")]
    public async Task<IActionResult> GetSession(Guid attemptId, CancellationToken cancellationToken) =>
        Respond(await _attempts.GetSessionAsync(attemptId, cancellationToken));

    /// <summary>Saves the answers that changed. Safe to repeat. 409 ATTEMPT_SUBMITTED or ATTEMPT_ENDED.</summary>
    [HttpPut("attempts/{attemptId:guid}/answers")]
    [RequestSizeLimit(MaxAnswersBodyBytes)]
    public async Task<IActionResult> SaveAnswers(Guid attemptId, [FromBody] SaveAnswersRequest request, CancellationToken cancellationToken) =>
        Respond(await _attempts.SaveAnswersAsync(attemptId, request, cancellationToken));

    /// <summary>Submits with every answer. Safe to repeat: a second call returns the first submit's time.</summary>
    [HttpPost("attempts/{attemptId:guid}/submit")]
    [RequestSizeLimit(MaxAnswersBodyBytes)]
    public async Task<IActionResult> Submit(Guid attemptId, [FromBody] SubmitAttemptRequest request, CancellationToken cancellationToken) =>
        Respond(await _attempts.SubmitAsync(attemptId, request, cancellationToken));
}

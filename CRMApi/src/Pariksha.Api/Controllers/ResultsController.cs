using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>What a student sees after a test: the report with every question, the leaderboard, and reporting a bad question.</summary>
[Route("api/v1")]
public sealed class ResultsController : ApiControllerBase
{
    private readonly IResultService _results;

    public ResultsController(IResultService results)
    {
        _results = results;
    }

    /// <summary>
    /// The score, rank, section and topic breakdown, and every question with the student's answer. A submitted attempt
    /// that has no score yet is scored first. 404 RESULT_NOT_FOUND, 409 NOT_SUBMITTED, 403 RESULT_NOT_PUBLISHED.
    /// The correct answers and solutions are left out when the test does not show them.
    /// </summary>
    [HttpGet("attempts/{attemptId:guid}/result")]
    [Authorize(Roles = Roles.TestTakerList)]
    public async Task<IActionResult> GetResult(Guid attemptId, CancellationToken cancellationToken) =>
        Respond(await _results.GetResultAsync(attemptId, cancellationToken));

    /// <summary>
    /// The top five, the student's own row and the rows next to it. Scope is all-india (default), my-city or my-batch.
    /// 403 RESULT_NOT_PUBLISHED, 404 RESULT_NOT_FOUND, 409 NO_CITY or NO_BATCH.
    /// </summary>
    [HttpGet("tests/{testId:guid}/leaderboard")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> GetLeaderboard(Guid testId, [FromQuery] string? scope, CancellationToken cancellationToken) =>
        Respond(await _results.GetLeaderboardAsync(testId, scope, cancellationToken));

    /// <summary>Tells the institute that a question looks wrong. 204. 404 QUESTION_NOT_IN_ATTEMPT, 422 for a bad category or note.</summary>
    [HttpPost("attempts/{attemptId:guid}/questions/{questionId:guid}/issues")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> ReportIssue(Guid attemptId, Guid questionId, [FromBody] ReportIssueRequest request, CancellationToken cancellationToken) =>
        RespondNoContent(await _results.ReportIssueAsync(attemptId, questionId, request, cancellationToken));
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>What an institute does about results: read the reports on questions, correct an answer key, score again, release results.</summary>
[Route("api/v1/admin")]
public sealed class AdminResultsController : ApiControllerBase
{
    private readonly IQuestionIssueService _issues;
    private readonly IKeyCorrectionService _corrections;

    public AdminResultsController(IQuestionIssueService issues, IKeyCorrectionService corrections)
    {
        _issues = issues;
        _corrections = corrections;
    }

    /// <summary>The reports students sent about questions, newest first. A teacher sees only the subjects they were given.</summary>
    [HttpGet("question-issues")]
    [Authorize(Policy = Permissions.EditQuestions)]
    public async Task<IActionResult> ListIssues([FromQuery] QuestionIssueQuery query, CancellationToken cancellationToken) =>
        Respond(await _issues.ListAsync(query, cancellationToken));

    /// <summary>Marks a report as dealt with. 204, also when it already was. 404 ISSUE_NOT_FOUND.</summary>
    [HttpPost("question-issues/{issueId:guid}/resolve")]
    [Authorize(Policy = Permissions.EditQuestions)]
    public async Task<IActionResult> ResolveIssue(Guid issueId, CancellationToken cancellationToken) =>
        RespondNoContent(await _issues.ResolveAsync(issueId, cancellationToken));

    /// <summary>
    /// Changes the correct answer of a question students have already answered, keeps the reason, and scores the affected
    /// attempts again. Institute admins only. 404 QUESTION_NOT_FOUND, 409 QUESTION_NOT_LOCKED or KEY_UNCHANGED, 422 KEY_INVALID.
    /// </summary>
    [HttpPost("questions/{questionId:guid}/correct-key")]
    [Authorize(Roles = Roles.InstituteAdmin)]
    public async Task<IActionResult> CorrectKey(Guid questionId, [FromBody] CorrectKeyRequest request, CancellationToken cancellationToken) =>
        Respond(await _corrections.CorrectKeyAsync(questionId, request, cancellationToken));

    /// <summary>Scores every attempt of a test again with the key as it is now. 404 TEST_NOT_FOUND.</summary>
    [HttpPost("tests/{testId:guid}/rescore")]
    [Authorize(Policy = Permissions.PublishTests)]
    public async Task<IActionResult> Rescore(Guid testId, CancellationToken cancellationToken) =>
        Respond(await _corrections.RescoreTestAsync(testId, cancellationToken));

    /// <summary>Lets students see the results of a test whose policy holds them back. 404 TEST_NOT_FOUND, 409 TEST_NOT_ENDED.</summary>
    [HttpPost("tests/{testId:guid}/publish-results")]
    [Authorize(Policy = Permissions.PublishTests)]
    public async Task<IActionResult> PublishResults(Guid testId, CancellationToken cancellationToken) =>
        Respond(await _corrections.PublishResultsAsync(testId, cancellationToken));
}

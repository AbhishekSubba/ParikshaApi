using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>The test builder, the tests table, and the way from draft to live: sent, approved, published. The same routes as the React app's adminTests.api.ts.</summary>
[Route("api/v1/admin")]
[Authorize(Policy = Permissions.PublishTests)]
public sealed class AdminTestsController : ApiControllerBase
{
    private readonly ITestService _tests;
    private readonly ISeriesService _series;

    public AdminTestsController(ITestService tests, ISeriesService series)
    {
        _tests = tests;
        _series = series;
    }

    /// <summary>Series to choose from, with no prices, so teachers can use it too.</summary>
    [HttpGet("series/options")]
    public async Task<IActionResult> SeriesOptions(CancellationToken cancellationToken) =>
        Respond(await _series.ListOptionsAsync(cancellationToken));

    /// <summary>The subjects the signed-in person may make tests of: all of them, or a teacher's own.</summary>
    [HttpGet("tests/my-subjects")]
    public async Task<IActionResult> MySubjects(CancellationToken cancellationToken) =>
        Respond(await _tests.GetMySubjectsAsync(cancellationToken));

    /// <summary>One page of tests: live ones first, then what is coming up, then finished tests.</summary>
    [HttpGet("tests")]
    public async Task<IActionResult> List([FromQuery] TestListQuery query, CancellationToken cancellationToken) =>
        Respond(await _tests.ListAsync(query, cancellationToken));

    /// <summary>A test with its sections and questions, for the builder.</summary>
    [HttpGet("tests/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await _tests.GetAsync(id, cancellationToken));

    /// <summary>Saves a new test as a draft.</summary>
    [HttpPost("tests")]
    public async Task<IActionResult> Create([FromBody] SaveTestRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _tests.CreateAsync(request, cancellationToken), test => $"/api/v1/admin/tests/{test.Id}");

    /// <summary>Saves changes to a test that has not opened. A live or finished test answers 409 TEST_LOCKED.</summary>
    [HttpPut("tests/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveTestRequest request, CancellationToken cancellationToken) =>
        Respond(await _tests.UpdateAsync(id, request, cancellationToken));

    /// <summary>Sends a complete draft to the Admins to check. 422 TEST_NOT_READY while anything is missing.</summary>
    [HttpPost("tests/{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken) =>
        Respond(await _tests.SubmitAsync(id, cancellationToken));

    /// <summary>Verifies a test, so that it may go live. 409 TEST_REVIEW_STATE when it was not sent.</summary>
    [HttpPost("tests/{id:guid}/approve")]
    [Authorize(Roles = Roles.AdminList)]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ApproveTestRequest request, CancellationToken cancellationToken) =>
        Respond(await _tests.ApproveAsync(id, request, cancellationToken));

    /// <summary>Sends a test back with a note of what has to change.</summary>
    [HttpPost("tests/{id:guid}/request-changes")]
    [Authorize(Roles = Roles.AdminList)]
    public async Task<IActionResult> RequestChanges(Guid id, [FromBody] RequestChangesRequest request, CancellationToken cancellationToken) =>
        Respond(await _tests.RequestChangesAsync(id, request, cancellationToken));

    /// <summary>Makes an approved test live, now or at a time to come. 409 TEST_NOT_APPROVED. It takes times only, never content.</summary>
    [HttpPost("tests/{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, [FromBody] PublishTestRequest request, CancellationToken cancellationToken) =>
        Respond(await _tests.PublishAsync(id, request, cancellationToken));

    /// <summary>Ends a live test. Students who are in the middle keep their time.</summary>
    [HttpPost("tests/{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, CancellationToken cancellationToken) =>
        Respond(await _tests.CloseAsync(id, cancellationToken));

    /// <summary>Puts questions from the bank into the sections of a test, each into the section that takes its subject.</summary>
    [HttpPost("tests/{id:guid}/questions")]
    public async Task<IActionResult> AddQuestions(Guid id, [FromBody] AddQuestionsToTestRequest request, CancellationToken cancellationToken) =>
        Respond(await _tests.AddQuestionsAsync(id, request, cancellationToken));
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>The test builder and the tests table. The same routes as the React app's adminTests.api.ts.</summary>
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

    /// <summary>Saves a new test and opens it for students in one step. Answers 422 TEST_NOT_READY while anything is missing.</summary>
    [HttpPost("tests/schedule")]
    public async Task<IActionResult> ScheduleNew([FromBody] ScheduleTestRequest request, CancellationToken cancellationToken) =>
        Respond(await _tests.ScheduleAsync(null, request, cancellationToken));

    /// <summary>Saves a test that already exists and opens it for students.</summary>
    [HttpPost("tests/{id:guid}/schedule")]
    public async Task<IActionResult> Schedule(Guid id, [FromBody] ScheduleTestRequest request, CancellationToken cancellationToken) =>
        Respond(await _tests.ScheduleAsync(id, request, cancellationToken));

    /// <summary>Puts questions from the bank into the sections of a test, each into the section that takes its subject.</summary>
    [HttpPost("tests/{id:guid}/questions")]
    public async Task<IActionResult> AddQuestions(Guid id, [FromBody] AddQuestionsToTestRequest request, CancellationToken cancellationToken) =>
        Respond(await _tests.AddQuestionsAsync(id, request, cancellationToken));
}

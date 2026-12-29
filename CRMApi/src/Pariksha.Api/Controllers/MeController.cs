using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>The student's own screens: home, series, completed tests, saved questions and the profile.</summary>
[Route("api/v1/me")]
[Authorize(Roles = Roles.Student)]
public sealed class MeController : ApiControllerBase
{
    /// <summary>The only status the list of tests accepts, as in the React app.</summary>
    private const string CompletedStatus = "completed";

    private readonly IStudentHomeService _home;

    public MeController(IStudentHomeService home)
    {
        _home = home;
    }

    /// <summary>The home screen: the test running now, the next test, a few numbers, the percentile trend and the series held.</summary>
    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard(CancellationToken cancellationToken) =>
        Respond(await _home.GetDashboardAsync(cancellationToken));

    /// <summary>The series the student holds, with the date each one is valid till.</summary>
    [HttpGet("series")]
    public async Task<IActionResult> ListSeries(CancellationToken cancellationToken) =>
        Respond(await _home.ListSeriesAsync(cancellationToken));

    /// <summary>The tests of one series, with the student's status and score on each. 403 NOT_ENTITLED when the series is not held.</summary>
    [HttpGet("series/{seriesId:guid}/tests")]
    public async Task<IActionResult> ListSeriesTests(Guid seriesId, CancellationToken cancellationToken) =>
        Respond(await _home.ListSeriesTestsAsync(seriesId, cancellationToken));

    /// <summary>The tests the student has finished, newest first. Only status=completed is supported.</summary>
    [HttpGet("tests")]
    public async Task<IActionResult> ListTests([FromQuery] string? status, CancellationToken cancellationToken)
    {
        if (!string.Equals(status, CompletedStatus, StringComparison.Ordinal))
        {
            return Fail(Errors.StatusUnsupported);
        }

        return Respond(await _home.ListCompletedTestsAsync(cancellationToken));
    }

    /// <summary>Saved questions, newest first.</summary>
    [HttpGet("bookmarks")]
    public async Task<IActionResult> ListBookmarks(CancellationToken cancellationToken) =>
        Respond(await _home.ListBookmarksAsync(cancellationToken));

    /// <summary>Saves a question from a result report. Saving the same question twice returns the first bookmark.</summary>
    [HttpPost("bookmarks")]
    public async Task<IActionResult> AddBookmark([FromBody] AddBookmarkRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _home.AddBookmarkAsync(request, cancellationToken), bookmark => $"/api/v1/me/bookmarks/{bookmark.Id}");

    /// <summary>Removes a bookmark. 204 even if it was already gone.</summary>
    [HttpDelete("bookmarks/{bookmarkId:guid}")]
    public async Task<IActionResult> RemoveBookmark(Guid bookmarkId, CancellationToken cancellationToken) =>
        RespondNoContent(await _home.RemoveBookmarkAsync(bookmarkId, cancellationToken));

    [HttpGet("profile")]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken) =>
        Respond(await _home.GetProfileAsync(cancellationToken));

    /// <summary>Changes the settings that were sent and leaves the others. Returns all of them.</summary>
    [HttpPatch("preferences")]
    public async Task<IActionResult> UpdatePreferences([FromBody] UpdatePreferencesRequest request, CancellationToken cancellationToken) =>
        Respond(await _home.UpdatePreferencesAsync(request, cancellationToken));
}

using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Results;
using Pariksha.Application.Validators;
using Pariksha.Domain.Results;

namespace Pariksha.Application.Services;

public sealed class StudentHomeService : IStudentHomeService
{
    /// <summary>How far back the day streak looks. A streak longer than this is shown as this long.</summary>
    private const int StreakLookbackDays = 400;

    private readonly IStudentHomeRepository _home;
    private readonly IResultRepository _results;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<AddBookmarkRequest> _bookmarkValidator;
    private readonly IValidator<UpdatePreferencesRequest> _preferencesValidator;

    public StudentHomeService(
        IStudentHomeRepository home,
        IResultRepository results,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<AddBookmarkRequest> bookmarkValidator,
        IValidator<UpdatePreferencesRequest> preferencesValidator)
    {
        _home = home;
        _results = results;
        _currentUser = currentUser;
        _clock = clock;
        _bookmarkValidator = bookmarkValidator;
        _preferencesValidator = preferencesValidator;
    }

    // ------------------------------------------------------------------ Home

    public async Task<Result<StudentDashboardDto>> GetDashboardAsync(CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        var now = _clock.UtcNow;
        var seriesTask = _home.GetSeriesAsync(tenantId, studentId, now, cancellationToken);
        var testsTask = _home.GetTestsAsync(tenantId, studentId, null, now, cancellationToken);
        var percentilesTask = _home.GetPercentilesAsync(tenantId, studentId, cancellationToken);
        var runningTask = _home.GetRunningAsync(tenantId, studentId, now, cancellationToken);
        var daysTask = _home.GetActiveDaysAsync(tenantId, studentId, now.AddDays(-StreakLookbackDays), cancellationToken);
        await Task.WhenAll(seriesTask, testsTask, percentilesTask, runningTask, daysTask);

        var tests = await testsTask;
        var percentiles = await percentilesTask;
        var running = await runningTask;
        var trend = StudentHomeBuilder.Trend(percentiles);
        var next = StudentHomeBuilder.NextTest(tests);

        return new StudentDashboardDto
        {
            NextTest = next is null ? null : StudentHomeBuilder.ToDto(next),
            Resume = running is null
                ? null
                : new DashboardResumeDto
                {
                    AttemptId = running.AttemptId,
                    TestId = running.TestId,
                    TestName = running.TestName,
                    Answered = running.Answered,
                    TotalQuestions = running.TotalQuestions,
                    MinutesLeft = running.MinutesLeft,
                },
            Stats = new StudentStatsDto
            {
                TestsTaken = tests.Count(test => test.Status == StudentTestStatuses.Completed),
                AvgPercentile = StudentHomeBuilder.AveragePercentile(percentiles),
                DayStreak = DayStreak.Count(await daysTask, IndiaTime.Today(now)),
            },
            PercentileTrend = trend,
            PercentileChange = StudentHomeBuilder.Change(trend),
            Series = StudentHomeBuilder.BuildSeries(await seriesTask, tests, percentiles),
        };
    }

    public async Task<Result<IReadOnlyList<EnrolledSeriesDto>>> ListSeriesAsync(CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        var now = _clock.UtcNow;
        var seriesTask = _home.GetSeriesAsync(tenantId, studentId, now, cancellationToken);
        var testsTask = _home.GetTestsAsync(tenantId, studentId, null, now, cancellationToken);
        var percentilesTask = _home.GetPercentilesAsync(tenantId, studentId, cancellationToken);
        await Task.WhenAll(seriesTask, testsTask, percentilesTask);

        return Result<IReadOnlyList<EnrolledSeriesDto>>.Success(
            StudentHomeBuilder.BuildSeries(await seriesTask, await testsTask, await percentilesTask));
    }

    public async Task<Result<IReadOnlyList<StudentTestDto>>> ListSeriesTestsAsync(Guid seriesId, CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        var now = _clock.UtcNow;
        var held = await _home.GetSeriesAsync(tenantId, studentId, now, cancellationToken);
        if (held.All(series => series.SeriesId != seriesId))
        {
            return Errors.SeriesNotFound;
        }

        var tests = await _home.GetTestsAsync(tenantId, studentId, seriesId, now, cancellationToken);
        return Result<IReadOnlyList<StudentTestDto>>.Success(tests.Select(StudentHomeBuilder.ToDto).ToList());
    }

    public async Task<Result<IReadOnlyList<StudentTestDto>>> ListCompletedTestsAsync(CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        var tests = await _home.GetTestsAsync(tenantId, studentId, null, _clock.UtcNow, cancellationToken);
        var completed = tests
            .Where(test => test.Status == StudentTestStatuses.Completed)
            .OrderByDescending(test => test.OpensAt)
            .Select(StudentHomeBuilder.ToDto)
            .ToList();

        return Result<IReadOnlyList<StudentTestDto>>.Success(completed);
    }

    // ------------------------------------------------------------------ Saved questions

    public async Task<Result<IReadOnlyList<BookmarkDto>>> ListBookmarksAsync(CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        var bookmarks = await _results.GetBookmarksAsync(tenantId, studentId, cancellationToken);
        return Result<IReadOnlyList<BookmarkDto>>.Success(bookmarks.Select(StudentHomeBuilder.ToDto).ToList());
    }

    public async Task<Result<BookmarkDto>> AddBookmarkAsync(AddBookmarkRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        request ??= new AddBookmarkRequest();
        var invalid = await _bookmarkValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var summary = await _results.GetSummaryAsync(tenantId, request.AttemptId, studentId, cancellationToken);
        if (summary is null)
        {
            return Errors.ResultNotFound;
        }

        if (!summary.IsSubmitted)
        {
            return Errors.NotSubmitted;
        }

        // The bookmark remembers "Q14": the place the question had on this student's paper.
        var review = await _results.GetReviewAsync(tenantId, summary.TestId, cancellationToken);
        var number = ResultReportBuilder.NumberOf(summary, review, request.QuestionId);
        if (number == 0)
        {
            return Errors.QuestionNotInAttempt;
        }

        var added = await _results.AddBookmarkAsync(tenantId, studentId, request.AttemptId, request.QuestionId, number, cancellationToken);
        switch (added.Code)
        {
            case "ok" when added.Id is { } id:
                var saved = (await _results.GetBookmarksAsync(tenantId, studentId, cancellationToken)).FirstOrDefault(bookmark => bookmark.Id == id);
                return saved is null
                    ? throw new InvalidOperationException($"Bookmark {id} was saved but cannot be read.")
                    : StudentHomeBuilder.ToDto(saved);

            case "not_found":
                return Errors.ResultNotFound;

            case "hidden":
                return Errors.AnswersHidden;

            case "not_in_attempt":
                return Errors.QuestionNotInAttempt;

            default:
                throw new InvalidOperationException($"fn_bookmarks_add returned an unexpected result: '{added.Code}'.");
        }
    }

    public async Task<Result> RemoveBookmarkAsync(Guid bookmarkId, CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        await _results.RemoveBookmarkAsync(tenantId, studentId, bookmarkId, cancellationToken);
        return Result.Success();
    }

    // ------------------------------------------------------------------ Profile

    public async Task<Result<StudentProfileDto>> GetProfileAsync(CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        var profile = await _home.GetProfileAsync(tenantId, studentId, cancellationToken);
        return profile is null ? Errors.StudentNotFound : StudentHomeBuilder.ToDto(profile);
    }

    public async Task<Result<StudentPreferencesDto>> UpdatePreferencesAsync(UpdatePreferencesRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        request ??= new UpdatePreferencesRequest();
        var invalid = await _preferencesValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var changed = await _home.UpdatePreferencesAsync(
            tenantId,
            studentId,
            request.QuestionLanguage,
            request.WhatsappReminders,
            request.ShowNameOnLeaderboard,
            request.WeeklyEmail,
            cancellationToken);
        if (changed == 0)
        {
            return Errors.StudentNotFound;
        }

        var profile = await _home.GetProfileAsync(tenantId, studentId, cancellationToken);
        return profile is null ? Errors.StudentNotFound : StudentHomeBuilder.ToPreferences(profile);
    }

    // ------------------------------------------------------------------ Helpers

    private bool TryGetStudent(out Guid tenantId, out Guid studentId)
    {
        tenantId = _currentUser.TenantId ?? Guid.Empty;
        studentId = _currentUser.UserId ?? Guid.Empty;
        return tenantId != Guid.Empty && studentId != Guid.Empty;
    }
}

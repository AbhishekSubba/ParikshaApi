using System.Text.Json;
using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Results;
using Pariksha.Application.Validators;
using Pariksha.Domain.Results;

namespace Pariksha.Application.Services;

public sealed class ResultService : IResultService
{
    /// <summary>How long a leaderboard copy lives. Scoring also makes it stale at once, so this is only a ceiling.</summary>
    private static readonly TimeSpan BoardLife = TimeSpan.FromSeconds(20);

    private static readonly JsonSerializerOptions CacheJson = new(JsonSerializerDefaults.Web);

    private readonly IResultRepository _results;
    private readonly IScoringService _scoring;
    private readonly IResultsCache _cache;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<ReportIssueRequest> _issueValidator;

    public ResultService(
        IResultRepository results,
        IScoringService scoring,
        IResultsCache cache,
        ICurrentUser currentUser,
        IValidator<ReportIssueRequest> issueValidator)
    {
        _results = results;
        _scoring = scoring;
        _cache = cache;
        _currentUser = currentUser;
        _issueValidator = issueValidator;
    }

    // ------------------------------------------------------------------ The report

    public async Task<Result<ResultReportDto>> GetResultAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        var summary = await _results.GetSummaryAsync(tenantId, attemptId, studentId, cancellationToken);
        if (summary is null)
        {
            return Errors.ResultNotFound;
        }

        if (!summary.IsSubmitted)
        {
            return Errors.NotSubmitted;
        }

        if (!summary.ResultsVisible)
        {
            return Errors.ResultNotPublished;
        }

        if (!summary.Scored)
        {
            // The scoring after the submit was missed, or the student is quicker than the sweep. Do it now.
            var scored = await _scoring.ScoreAttemptAsync(tenantId, attemptId, cancellationToken);
            if (scored.IsFailure)
            {
                return scored.Error.Code == Errors.AttemptNotFound.Code ? Errors.ResultNotFound : scored.Error;
            }

            summary = await _results.GetSummaryAsync(tenantId, attemptId, studentId, cancellationToken);
            if (summary is null || !summary.Scored)
            {
                throw new InvalidOperationException($"Attempt {attemptId} was scored but its result cannot be read.");
            }
        }

        var position = await _results.GetPositionAsync(tenantId, attemptId, LeaderboardScopes.AllIndia, cancellationToken);
        if (position.Code != "ok")
        {
            return Errors.ResultNotFound;
        }

        var sectionsTask = _results.GetAttemptSectionsAsync(tenantId, attemptId, cancellationToken);
        var questionsTask = _results.GetAttemptQuestionsAsync(tenantId, attemptId, cancellationToken);
        var reviewTask = _results.GetReviewAsync(tenantId, summary.TestId, cancellationToken);
        var averagesTask = _results.GetSectionAveragesAsync(tenantId, summary.TestId, cancellationToken);
        var bookmarksTask = _results.GetBookmarkIdsAsync(tenantId, studentId, summary.TestId, cancellationToken);
        await Task.WhenAll(sectionsTask, questionsTask, reviewTask, averagesTask, bookmarksTask);

        return ResultReportBuilder.Build(
            summary,
            position,
            await sectionsTask,
            await questionsTask,
            await reviewTask,
            await averagesTask,
            await bookmarksTask);
    }

    // ------------------------------------------------------------------ The leaderboard

    public async Task<Result<LeaderboardViewDto>> GetLeaderboardAsync(Guid testId, string? scope, CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        scope = string.IsNullOrWhiteSpace(scope) ? LeaderboardScopes.AllIndia : scope.Trim();
        if (!LeaderboardScopes.IsValid(scope))
        {
            return Errors.ValidationField("scope", "Use all-india, my-batch or my-city.");
        }

        var version = await _cache.GetVersionAsync(tenantId, testId, cancellationToken);
        var cacheKey = $"lb:{tenantId:N}:{testId:N}:{scope}:{studentId:N}:v{version}";

        var cached = await _cache.GetAsync(cacheKey, cancellationToken);
        if (cached is not null && TryRead(cached) is { } hit)
        {
            return hit;
        }

        var head = await _results.GetBoardSummaryAsync(tenantId, testId, studentId, scope, cancellationToken);
        switch (head.Code)
        {
            case "ok":
                break;
            case "not_found":
            case "no_result":
                return Errors.TestNotFound;
            case "no_city":
                return Errors.NoCity;
            case "no_batch":
                return Errors.NoBatch;
            default:
                throw new InvalidOperationException($"fn_results_board_summary returned an unexpected result: '{head.Code}'.");
        }

        if (!head.ResultsVisible)
        {
            return Errors.ResultNotPublished;
        }

        var rows = await _results.GetBoardRowsAsync(
            tenantId, testId, studentId, scope, ResultLimits.LeaderboardTop, ResultLimits.LeaderboardAround, cancellationToken);

        var entries = rows
            .OrderBy(row => row.Rank)
            .Select(row => new LeaderboardEntryDto
            {
                Rank = row.Rank,
                DisplayName = LeaderboardNames.Display(row.FullName, row.ShowName, row.IsYou),
                City = row.City,
                Score = row.Score,
                IsYou = row.IsYou,
            })
            .ToList();

        var view = new LeaderboardViewDto
        {
            TestId = testId,
            TestName = string.IsNullOrWhiteSpace(head.SeriesLabel) ? head.TestName : $"{head.SeriesLabel} · {head.TestName}",
            Scope = scope,
            TotalStudents = head.Total,
            You = new LeaderboardYouDto { Rank = head.Rank, Score = head.Score, MaxScore = head.MaxScore, Percentile = head.Percentile },
            Top = entries.Take(ResultLimits.LeaderboardTop).ToList(),
            Near = entries.Skip(ResultLimits.LeaderboardTop).ToList(),
        };

        await _cache.SetAsync(cacheKey, JsonSerializer.Serialize(view, CacheJson), BoardLife, cancellationToken);
        return view;
    }

    // ------------------------------------------------------------------ A note about a question

    public async Task<Result> ReportIssueAsync(Guid attemptId, Guid questionId, ReportIssueRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        request ??= new ReportIssueRequest();
        var invalid = await _issueValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var code = await _results.CreateIssueAsync(tenantId, studentId, attemptId, questionId, request.Category, request.Note.Trim(), cancellationToken);
        return code switch
        {
            "ok" => Result.Success(),
            "not_found" => Errors.ResultNotFound,
            "hidden" => Errors.ResultNotPublished,
            "not_in_attempt" => Errors.QuestionNotInAttempt,
            _ => throw new InvalidOperationException($"fn_issues_create returned an unexpected result: '{code}'."),
        };
    }

    // ------------------------------------------------------------------ Helpers

    private bool TryGetStudent(out Guid tenantId, out Guid studentId)
    {
        tenantId = _currentUser.TenantId ?? Guid.Empty;
        studentId = _currentUser.UserId ?? Guid.Empty;
        return tenantId != Guid.Empty && studentId != Guid.Empty;
    }

    /// <summary>A copy that cannot be read (written by an older version of the code) is the same as a miss.</summary>
    private static LeaderboardViewDto? TryRead(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<LeaderboardViewDto>(json, CacheJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

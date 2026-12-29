using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>What a student reads after a test: the report, the leaderboard, and a note to the institute about a question.</summary>
public interface IResultService
{
    /// <summary>
    /// The full report of a submitted attempt of the current student, scoring it first if that has not happened yet.
    /// 404 RESULT_NOT_FOUND, 409 NOT_SUBMITTED, 403 RESULT_NOT_PUBLISHED.
    /// </summary>
    Task<Result<ResultReportDto>> GetResultAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>
    /// The top of a test's leaderboard and the students around the current student. Scope is all-india, my-city or
    /// my-batch. 404 TEST_NOT_FOUND, 403 RESULT_NOT_PUBLISHED, 409 NO_CITY or NO_BATCH.
    /// </summary>
    Task<Result<LeaderboardViewDto>> GetLeaderboardAsync(Guid testId, string? scope, CancellationToken cancellationToken);

    /// <summary>Tells the institute a question or its solution looks wrong. 404 RESULT_NOT_FOUND or QUESTION_NOT_IN_ATTEMPT.</summary>
    Task<Result> ReportIssueAsync(Guid attemptId, Guid questionId, ReportIssueRequest request, CancellationToken cancellationToken);
}

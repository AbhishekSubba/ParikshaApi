using Pariksha.Application.Common;

namespace Pariksha.Application.Services;

/// <summary>What scoring one attempt found out, for whoever needs to react.</summary>
public sealed record ScoredAttempt(Guid TestId, Guid StudentId, bool IsRanked);

/// <summary>How a run of rescoring went.</summary>
public sealed record RescoreSummary(int Rescored, int Failed);

public interface IScoringService
{
    /// <summary>
    /// Marks one submitted attempt against the answer key and saves the result, then tells the leaderboard readers.
    /// Safe to run again for the same attempt: the earlier score is replaced. ATTEMPT_NOT_FOUND, NOT_SUBMITTED.
    /// </summary>
    Task<Result<ScoredAttempt>> ScoreAttemptAsync(Guid tenantId, Guid attemptId, CancellationToken cancellationToken);

    /// <summary>
    /// Scores the submitted attempts that have no score, in case the scoring right after a submit was lost (the server
    /// stopped, the database was busy). Returns how many it scored.
    /// </summary>
    Task<int> SweepAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Scores the attempts of a test again, or of every test that uses a question, with the answer key as it is now.
    /// <paramref name="onProgress"/> is told how many are done, every few attempts.
    /// </summary>
    Task<RescoreSummary> RescoreAsync(Guid tenantId, Guid? testId, Guid? questionId, Func<int, Task>? onProgress, CancellationToken cancellationToken);
}

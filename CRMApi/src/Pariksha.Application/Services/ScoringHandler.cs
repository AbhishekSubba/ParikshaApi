using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;

namespace Pariksha.Application.Services;

/// <summary>
/// Scores an attempt the moment it is submitted. A failure is logged and does not undo the submit: the attempt is
/// scored later, by the sweep or when the student opens the result.
/// </summary>
public sealed class ScoringHandler : IAttemptSubmittedHandler
{
    private readonly IScoringService _scoring;
    private readonly ILogger<ScoringHandler> _logger;

    public ScoringHandler(IScoringService scoring, ILogger<ScoringHandler> logger)
    {
        _scoring = scoring;
        _logger = logger;
    }

    public async Task HandleAsync(AttemptSubmitted attempt, CancellationToken cancellationToken)
    {
        var result = await _scoring.ScoreAttemptAsync(attempt.TenantId, attempt.AttemptId, cancellationToken);
        if (result.IsFailure)
        {
            _logger.LogWarning(
                "Attempt {AttemptId} was not scored right after the submit: {Code}. The sweep will try again.",
                attempt.AttemptId,
                result.Error.Code);
        }
    }
}

/// <summary>The notifier used when nothing is listening for leaderboard changes. The API replaces it with the SignalR one.</summary>
public sealed class NullResultsNotifier : IResultsNotifier
{
    public Task LeaderboardChangedAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>Used when background jobs are off: it queues nothing, so the correction is applied inside the request.</summary>
public sealed class NoopRescoreScheduler : IRescoreScheduler
{
    public bool TryEnqueue(Guid tenantId, Guid? testId, Guid? questionId, Guid? correctionId) => false;
}

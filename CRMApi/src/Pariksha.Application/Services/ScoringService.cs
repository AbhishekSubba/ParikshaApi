using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Attempts;
using Pariksha.Domain.Results;

namespace Pariksha.Application.Services;

public sealed class ScoringService : IScoringService
{
    /// <summary>A rescore tells its caller how far it is after this many attempts.</summary>
    private const int ProgressEvery = 25;

    private readonly IAttemptRepository _attempts;
    private readonly IResultRepository _results;
    private readonly IResultsCache _cache;
    private readonly IResultsNotifier _notifier;
    private readonly IClock _clock;
    private readonly ILogger<ScoringService> _logger;

    public ScoringService(
        IAttemptRepository attempts,
        IResultRepository results,
        IResultsCache cache,
        IResultsNotifier notifier,
        IClock clock,
        ILogger<ScoringService> logger)
    {
        _attempts = attempts;
        _results = results;
        _cache = cache;
        _notifier = notifier;
        _clock = clock;
        _logger = logger;
    }

    public async Task<Result<ScoredAttempt>> ScoreAttemptAsync(Guid tenantId, Guid attemptId, CancellationToken cancellationToken)
    {
        var attempt = await _attempts.GetAsync(tenantId, attemptId, null, cancellationToken);
        if (attempt is null)
        {
            return Errors.AttemptNotFound;
        }

        var key = await LoadKeyAsync(tenantId, attempt.TestId, cancellationToken);
        var scored = await ScoreCoreAsync(tenantId, attempt, key, cancellationToken);
        if (scored.IsSuccess)
        {
            await PublishChangeAsync(tenantId, scored.Value.TestId);
        }

        return scored;
    }

    public async Task<int> SweepAsync(CancellationToken cancellationToken)
    {
        var unscored = await _results.GetUnscoredAsync(_clock.UtcNow, ResultLimits.SweepBatchSize, cancellationToken);

        var scored = 0;
        foreach (var item in unscored)
        {
            try
            {
                var result = await ScoreAttemptAsync(item.TenantId, item.AttemptId, cancellationToken);
                if (result.IsSuccess)
                {
                    scored++;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One bad attempt must not stop the others. The next sweep tries it again.
                _logger.LogError(exception, "Could not score the attempt {AttemptId}.", item.AttemptId);
            }
        }

        if (scored > 0)
        {
            _logger.LogInformation("The sweep scored {Count} attempts that had no score.", scored);
        }

        return scored;
    }

    public async Task<RescoreSummary> RescoreAsync(Guid tenantId, Guid? testId, Guid? questionId, Func<int, Task>? onProgress, CancellationToken cancellationToken)
    {
        var targets = await _results.GetRescoreTargetsAsync(tenantId, testId, questionId, cancellationToken);

        var rescored = 0;
        var failed = 0;

        foreach (var test in targets.GroupBy(target => target.TestId))
        {
            // The answer key is read once for a test, not once for each of its attempts.
            var key = await LoadKeyAsync(tenantId, test.Key, cancellationToken);

            foreach (var target in test)
            {
                try
                {
                    var attempt = await _attempts.GetAsync(tenantId, target.AttemptId, null, cancellationToken);
                    var result = attempt is null
                        ? Errors.AttemptNotFound
                        : await ScoreCoreAsync(tenantId, attempt, key, cancellationToken);

                    if (result.IsSuccess)
                    {
                        rescored++;
                    }
                    else
                    {
                        failed++;
                    }
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    failed++;
                    _logger.LogError(exception, "Could not score the attempt {AttemptId} again.", target.AttemptId);
                }

                if (onProgress is not null && (rescored + failed) % ProgressEvery == 0)
                {
                    await onProgress(rescored);
                }
            }

            // Once for the test: its leaderboard and every rank in it have moved.
            await PublishChangeAsync(tenantId, test.Key);
        }

        return new RescoreSummary(rescored, failed);
    }

    // ------------------------------------------------------------------ Helpers

    private async Task<IReadOnlyList<ScoringQuestion>> LoadKeyAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken)
    {
        var rows = await _results.GetKeyAsync(tenantId, testId, cancellationToken);
        return rows.Select(ScoringQuestion.From).ToList();
    }

    private async Task<Result<ScoredAttempt>> ScoreCoreAsync(
        Guid tenantId,
        AttemptRecord attempt,
        IReadOnlyList<ScoringQuestion> key,
        CancellationToken cancellationToken)
    {
        if (!attempt.IsSubmitted)
        {
            return Errors.NotSubmitted;
        }

        var answers = await _attempts.GetAnswersAsync(tenantId, attempt.AttemptId, cancellationToken);
        var card = Scorer.Score(key, answers, attempt.PaperSeed, attempt.ShuffleQuestions, attempt.ShuffleOptions);

        var saved = await _results.SaveAsync(tenantId, attempt.AttemptId, card, _clock.UtcNow, cancellationToken);
        switch (saved.Code)
        {
            case "ok" when saved.TestId is { } testId && saved.StudentId is { } studentId:
                return new ScoredAttempt(testId, studentId, saved.IsRanked);

            case "not_found":
                return Errors.AttemptNotFound;

            case "not_submitted":
                return Errors.NotSubmitted;

            default:
                throw new InvalidOperationException($"fn_results_save returned an unexpected result: '{saved.Code}'.");
        }
    }

    /// <summary>A leaderboard that cannot be told about a new score is stale for a few seconds, never wrong for long. It must not fail the scoring.</summary>
    private async Task PublishChangeAsync(Guid tenantId, Guid testId)
    {
        try
        {
            await _cache.BumpVersionAsync(tenantId, testId, CancellationToken.None);
            await _notifier.LeaderboardChangedAsync(tenantId, testId, CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not tell the leaderboard readers about test {TestId}.", testId);
        }
    }
}

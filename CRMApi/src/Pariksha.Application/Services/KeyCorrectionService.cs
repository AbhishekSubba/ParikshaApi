using FluentValidation;
using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Services;

public sealed class KeyCorrectionService : IKeyCorrectionService
{
    private readonly IResultRepository _results;
    private readonly ITestRepository _tests;
    private readonly IScoringService _scoring;
    private readonly IRescoreScheduler _scheduler;
    private readonly IResultsCache _cache;
    private readonly IResultsNotifier _notifier;
    private readonly IRichTextSanitizer _sanitizer;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<CorrectKeyRequest> _validator;
    private readonly ILogger<KeyCorrectionService> _logger;

    public KeyCorrectionService(
        IResultRepository results,
        ITestRepository tests,
        IScoringService scoring,
        IRescoreScheduler scheduler,
        IResultsCache cache,
        IResultsNotifier notifier,
        IRichTextSanitizer sanitizer,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<CorrectKeyRequest> validator,
        ILogger<KeyCorrectionService> logger)
    {
        _results = results;
        _tests = tests;
        _scoring = scoring;
        _scheduler = scheduler;
        _cache = cache;
        _notifier = notifier;
        _sanitizer = sanitizer;
        _currentUser = currentUser;
        _clock = clock;
        _validator = validator;
        _logger = logger;
    }

    public async Task<Result<CorrectKeyResponse>> CorrectKeyAsync(Guid questionId, CorrectKeyRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request ??= new CorrectKeyRequest();
        var invalid = await _validator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var solutionHtml = request.Solution is { } solution ? _sanitizer.Sanitize(solution.Html) : null;
        if (solutionHtml is not null && RichTextRules.IsBlank(solutionHtml))
        {
            return Errors.ValidationField("solution", "Write the solution, or leave it out to keep the one there is.");
        }

        var keys = request.CorrectKeys is { Count: > 0 }
            ? request.CorrectKeys.OrderBy(key => key, StringComparer.Ordinal).ToList()
            : null;

        var corrected = await _results.CorrectKeyAsync(
            tenantId,
            questionId,
            userId,
            keys,
            request.NumericAnswer,
            request.NumericTolerance,
            request.AlternateAnswers.ToAlternates(),
            request.MarksToAll,
            solutionHtml,
            request.Reason.Trim(),
            _clock.UtcNow,
            cancellationToken);

        switch (corrected.Code)
        {
            case "ok" when corrected.CorrectionId is { } correctionId:
                var finished = await RescoreNowOrLaterAsync(tenantId, null, questionId, correctionId, corrected.AttemptsToRescore, cancellationToken);
                return new CorrectKeyResponse
                {
                    CorrectionId = correctionId,
                    AttemptsToRescore = corrected.AttemptsToRescore,
                    Finished = finished,
                };

            case "not_found":
                return Errors.QuestionNotFound;

            case "not_locked":
                return Errors.QuestionNotLocked;

            case "no_change":
                return Errors.KeyUnchanged;

            case "invalid_keys":
                return Errors.KeyInvalid("The new answer does not fit this question: use letters it has (one for a single-answer question), or a number for a numerical question.");

            default:
                throw new InvalidOperationException($"fn_questions_correct_key returned an unexpected result: '{corrected.Code}'.");
        }
    }

    public async Task RunRescoreAsync(Guid tenantId, Guid? testId, Guid? questionId, Guid? correctionId, CancellationToken cancellationToken)
    {
        Func<int, Task>? onProgress = null;
        if (correctionId is { } progressId)
        {
            onProgress = rescored => _results.UpdateCorrectionProgressAsync(tenantId, progressId, rescored, false, _clock.UtcNow, CancellationToken.None);
        }

        var summary = await _scoring.RescoreAsync(tenantId, testId, questionId, onProgress, cancellationToken);

        if (correctionId is { } correction)
        {
            // A correction is finished only when every attempt was scored again. If some failed it stays open, and
            // "score this test again" finishes the job.
            await _results.UpdateCorrectionProgressAsync(tenantId, correction, summary.Rescored, summary.Failed == 0, _clock.UtcNow, CancellationToken.None);
        }

        if (summary.Failed > 0)
        {
            _logger.LogWarning(
                "{Failed} attempts could not be scored again (test {TestId}, question {QuestionId}). {Rescored} were.",
                summary.Failed,
                testId,
                questionId,
                summary.Rescored);
        }
    }

    public async Task<Result<RescoreResponse>> RescoreTestAsync(Guid testId, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        if (await _tests.GetAsync(tenantId, testId, cancellationToken) is null)
        {
            return Errors.TestNotFound;
        }

        if (QueueRescore(tenantId, testId, null, null))
        {
            return new RescoreResponse { Rescored = 0, Queued = true };
        }

        var summary = await _scoring.RescoreAsync(tenantId, testId, null, null, cancellationToken);
        return new RescoreResponse { Rescored = summary.Rescored, Queued = false };
    }

    public async Task<Result<PublishResultsResponse>> PublishResultsAsync(Guid testId, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var code = await _results.PublishResultsAsync(tenantId, testId, _clock.UtcNow, cancellationToken);
        switch (code)
        {
            case "ok":
                // Students who have the leaderboard open can now see it: tell them to read it again.
                try
                {
                    await _cache.BumpVersionAsync(tenantId, testId, CancellationToken.None);
                    await _notifier.LeaderboardChangedAsync(tenantId, testId, CancellationToken.None);
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(exception, "Results of test {TestId} are released, but the readers could not be told.", testId);
                }

                return new PublishResultsResponse { TestId = testId };

            case "not_found":
                return Errors.TestNotFound;

            case "not_finished":
                return Errors.TestNotEnded;

            default:
                throw new InvalidOperationException($"fn_tests_publish_results returned an unexpected result: '{code}'.");
        }
    }

    // ------------------------------------------------------------------ Helpers

    /// <summary>Queues the rescore, or does it now when nothing can run it later. True when the new scores are saved.</summary>
    private async Task<bool> RescoreNowOrLaterAsync(
        Guid tenantId,
        Guid? testId,
        Guid questionId,
        Guid correctionId,
        int attempts,
        CancellationToken cancellationToken)
    {
        if (attempts == 0)
        {
            await _results.UpdateCorrectionProgressAsync(tenantId, correctionId, 0, true, _clock.UtcNow, cancellationToken);
            return true;
        }

        if (QueueRescore(tenantId, testId, questionId, correctionId))
        {
            return false;
        }

        await RunRescoreAsync(tenantId, testId, questionId, correctionId, cancellationToken);
        return true;
    }

    private bool QueueRescore(Guid tenantId, Guid? testId, Guid? questionId, Guid? correctionId)
    {
        try
        {
            return _scheduler.TryEnqueue(tenantId, testId, questionId, correctionId);
        }
        catch (Exception exception)
        {
            // The queue is down. The work is done inside the request instead of being lost.
            _logger.LogError(exception, "Could not queue the rescore. It runs now instead.");
            return false;
        }
    }
}

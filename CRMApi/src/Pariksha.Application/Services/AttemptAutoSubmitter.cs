using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;
using Pariksha.Domain.Attempts;

namespace Pariksha.Application.Services;

public sealed class AttemptAutoSubmitter : IAttemptAutoSubmitter
{
    /// <summary>How many attempts one sweep takes. A busy minute at the end of a big test is a few hundred.</summary>
    public const int SweepBatchSize = 500;

    private readonly IAttemptRepository _attempts;
    private readonly IClock _clock;
    private readonly AttemptSubmissionNotifier _notifier;
    private readonly ILogger<AttemptAutoSubmitter> _logger;

    public AttemptAutoSubmitter(
        IAttemptRepository attempts,
        IClock clock,
        AttemptSubmissionNotifier notifier,
        ILogger<AttemptAutoSubmitter> logger)
    {
        _attempts = attempts;
        _clock = clock;
        _notifier = notifier;
        _logger = logger;
    }

    public async Task<bool> SubmitExpiredAsync(Guid tenantId, Guid attemptId, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;

        // A job can be early, or the student can have submitted already. Only an attempt past its deadline is ended here.
        var attempt = await _attempts.GetAsync(tenantId, attemptId, null, cancellationToken);
        if (attempt is null || attempt.IsSubmitted || attempt.DeadlineAt >= now)
        {
            return false;
        }

        var result = await _attempts.SubmitAsync(tenantId, attemptId, null, [], 0, SubmitReasons.Timeout, now, cancellationToken);
        if (result is not { Code: "ok", NewlySubmitted: true, TestId: { } testId, StudentId: { } studentId, SubmittedAt: { } submittedAt })
        {
            return false;
        }

        await _notifier.PublishAsync(new AttemptSubmitted(tenantId, attemptId, testId, studentId, submittedAt));
        return true;
    }

    public async Task<int> SweepAsync(CancellationToken cancellationToken)
    {
        var expired = await _attempts.GetExpiredAsync(_clock.UtcNow, SweepBatchSize, cancellationToken);

        var submitted = 0;
        foreach (var attempt in expired)
        {
            try
            {
                if (await SubmitExpiredAsync(attempt.TenantId, attempt.AttemptId, cancellationToken))
                {
                    submitted++;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One bad attempt must not stop the others. The next sweep tries it again.
                _logger.LogError(exception, "Could not submit the expired attempt {AttemptId}.", attempt.AttemptId);
            }
        }

        if (submitted > 0)
        {
            _logger.LogInformation("The sweep submitted {Count} attempts whose time was up.", submitted);
        }

        return submitted;
    }
}

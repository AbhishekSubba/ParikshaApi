using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;

namespace Pariksha.Application.Services;

/// <summary>
/// Tells every <see cref="IAttemptSubmittedHandler"/> that an attempt was submitted. The submit is already saved when
/// this runs, so a handler that fails is logged and the others still run. The request's cancellation token is not used:
/// a student closing the page the moment after submitting must not stop the scoring.
/// </summary>
public sealed class AttemptSubmissionNotifier
{
    private readonly IReadOnlyList<IAttemptSubmittedHandler> _handlers;
    private readonly ILogger<AttemptSubmissionNotifier> _logger;

    public AttemptSubmissionNotifier(IEnumerable<IAttemptSubmittedHandler> handlers, ILogger<AttemptSubmissionNotifier> logger)
    {
        _handlers = handlers.ToList();
        _logger = logger;
    }

    public async Task PublishAsync(AttemptSubmitted attempt)
    {
        foreach (var handler in _handlers)
        {
            try
            {
                await handler.HandleAsync(attempt, CancellationToken.None);
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "{Handler} failed for attempt {AttemptId} of test {TestId}. The attempt stays submitted.",
                    handler.GetType().Name,
                    attempt.AttemptId,
                    attempt.TestId);
            }
        }
    }
}

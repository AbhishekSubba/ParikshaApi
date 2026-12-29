using Hangfire;
using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Services;

namespace Pariksha.Infrastructure.Jobs;

/// <summary>
/// Every five minutes, scores the submitted attempts that have no score, in case the scoring right after a submit was
/// lost (the server stopped, the database was busy). Running it twice in a row changes nothing the second time.
/// </summary>
public sealed class ResultsSweepJob
{
    private readonly IScoringService _scoring;
    private readonly ILogger<ResultsSweepJob> _logger;

    public ResultsSweepJob(IScoringService scoring, ILogger<ResultsSweepJob> logger)
    {
        _scoring = scoring;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var scored = await _scoring.SweepAsync(cancellationToken);
        _logger.LogDebug("Results sweep done: {Count} scored.", scored);
    }
}

/// <summary>Scores attempts again after an answer key was corrected, or when an admin asks for one test to be scored again.</summary>
public sealed class RescoreJob
{
    private readonly IKeyCorrectionService _corrections;

    public RescoreJob(IKeyCorrectionService corrections)
    {
        _corrections = corrections;
    }

    // A rescore changes scores, so a failed run is tried a few times, not ten. Scoring one attempt twice is harmless.
    [AutomaticRetry(Attempts = 3)]
    public Task RunAsync(Guid tenantId, Guid? testId, Guid? questionId, Guid? correctionId, CancellationToken cancellationToken) =>
        _corrections.RunRescoreAsync(tenantId, testId, questionId, correctionId, cancellationToken);
}

/// <summary>Hands a rescore to Hangfire.</summary>
public sealed class HangfireRescoreScheduler : IRescoreScheduler
{
    private readonly IBackgroundJobClient _jobs;

    public HangfireRescoreScheduler(IBackgroundJobClient jobs)
    {
        _jobs = jobs;
    }

    public bool TryEnqueue(Guid tenantId, Guid? testId, Guid? questionId, Guid? correctionId)
    {
        _jobs.Enqueue<RescoreJob>(job => job.RunAsync(tenantId, testId, questionId, correctionId, CancellationToken.None));
        return true;
    }
}

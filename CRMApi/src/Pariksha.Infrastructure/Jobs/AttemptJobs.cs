using Hangfire;
using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Services;

namespace Pariksha.Infrastructure.Jobs;

/// <summary>
/// Submits one attempt when its time is up, scheduled at the moment the attempt starts. If the student has submitted by
/// then, or the job runs early, it does nothing.
/// </summary>
public sealed class AttemptAutoSubmitJob
{
    private readonly IAttemptAutoSubmitter _submitter;

    public AttemptAutoSubmitJob(IAttemptAutoSubmitter submitter)
    {
        _submitter = submitter;
    }

    public Task RunAsync(Guid tenantId, Guid attemptId, CancellationToken cancellationToken) =>
        _submitter.SubmitExpiredAsync(tenantId, attemptId, cancellationToken);
}

/// <summary>
/// Every minute, submits any attempt that is past its time, in case a scheduled job was lost (the queue was cleared,
/// the server restarted at the wrong moment). Running it twice in a row changes nothing the second time.
/// </summary>
public sealed class AttemptSweepJob
{
    private readonly IAttemptAutoSubmitter _submitter;
    private readonly ILogger<AttemptSweepJob> _logger;

    public AttemptSweepJob(IAttemptAutoSubmitter submitter, ILogger<AttemptSweepJob> logger)
    {
        _submitter = submitter;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var submitted = await _submitter.SweepAsync(cancellationToken);
        _logger.LogDebug("Attempt sweep done: {Count} submitted.", submitted);
    }
}

/// <summary>Schedules the automatic submit with Hangfire.</summary>
public sealed class HangfireAttemptScheduler : IAttemptScheduler
{
    private readonly IBackgroundJobClient _jobs;

    public HangfireAttemptScheduler(IBackgroundJobClient jobs)
    {
        _jobs = jobs;
    }

    public void ScheduleAutoSubmit(Guid tenantId, Guid attemptId, DateTimeOffset runAt) =>
        _jobs.Schedule<AttemptAutoSubmitJob>(job => job.RunAsync(tenantId, attemptId, CancellationToken.None), runAt);
}

/// <summary>Used when Hangfire is switched off. The attempts are then submitted by the sweep, if it runs anywhere, or when a student next opens them.</summary>
public sealed class NoopAttemptScheduler : IAttemptScheduler
{
    public void ScheduleAutoSubmit(Guid tenantId, Guid attemptId, DateTimeOffset runAt)
    {
    }
}

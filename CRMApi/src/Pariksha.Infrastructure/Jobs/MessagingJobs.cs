using Hangfire;
using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Services;

namespace Pariksha.Infrastructure.Jobs;

/// <summary>
/// Every minute, sends the queued WhatsApp messages. A run sends at most <see cref="MessagingSettings.MaxMessagesPerRun"/>, so one big
/// campaign is sent over a few runs. Two servers running it together is safe: the database gives each message to one of them.
/// </summary>
public sealed class MessagingDispatchJob
{
    private readonly IMessagingWorker _worker;
    private readonly ILogger<MessagingDispatchJob> _logger;

    public MessagingDispatchJob(IMessagingWorker worker, ILogger<MessagingDispatchJob> logger)
    {
        _worker = worker;
        _logger = logger;
    }

    // The next run is a minute away, so a failed run is not retried: the retry would only compete with it.
    [AutomaticRetry(Attempts = 0)]
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var handled = await _worker.DispatchAsync(cancellationToken);
        if (handled > 0)
        {
            _logger.LogInformation("WhatsApp dispatch done: {Count} messages handled.", handled);
        }
    }
}

/// <summary>Every minute, starts the campaigns whose time has come: the scheduled ones, and any "send now" that was never started.</summary>
public sealed class MessagingCampaignsJob
{
    private readonly IMessagingWorker _worker;
    private readonly ILogger<MessagingCampaignsJob> _logger;

    public MessagingCampaignsJob(IMessagingWorker worker, ILogger<MessagingCampaignsJob> logger)
    {
        _worker = worker;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 0)]
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var started = await _worker.StartDueCampaignsAsync(cancellationToken);
        if (started > 0)
        {
            _logger.LogInformation("{Count} WhatsApp campaigns started.", started);
        }
    }
}

/// <summary>Every minute, sends new templates to WhatsApp for approval and writes down the answers it has given.</summary>
public sealed class MessagingTemplatesJob
{
    private readonly IMessagingWorker _worker;
    private readonly ILogger<MessagingTemplatesJob> _logger;

    public MessagingTemplatesJob(IMessagingWorker worker, ILogger<MessagingTemplatesJob> logger)
    {
        _worker = worker;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 0)]
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var answered = await _worker.SyncTemplateReviewsAsync(cancellationToken);
        if (answered > 0)
        {
            _logger.LogInformation("WhatsApp answered about {Count} templates.", answered);
        }
    }
}

/// <summary>Every five minutes, puts back messages that a worker left half sent when it stopped.</summary>
public sealed class MessagingCleanupJob
{
    private readonly IMessagingWorker _worker;

    public MessagingCleanupJob(IMessagingWorker worker)
    {
        _worker = worker;
    }

    [AutomaticRetry(Attempts = 0)]
    public Task RunAsync(CancellationToken cancellationToken) => _worker.UnlockStaleAsync(cancellationToken);
}

/// <summary>
/// Starts one campaign right after "send now" or "send", and then sends what it queued, so the first messages do not wait for the
/// next minute. If this job is lost, the per-minute jobs do the same work.
/// </summary>
public sealed class StartCampaignJob
{
    private readonly IMessagingWorker _worker;

    public StartCampaignJob(IMessagingWorker worker)
    {
        _worker = worker;
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task RunAsync(Guid tenantId, Guid campaignId, CancellationToken cancellationToken)
    {
        if (await _worker.StartCampaignAsync(tenantId, campaignId, cancellationToken))
        {
            await _worker.DispatchAsync(cancellationToken);
        }
    }
}

/// <summary>Hands the start of a campaign to Hangfire.</summary>
public sealed class HangfireMessagingScheduler : IMessagingScheduler
{
    private readonly IBackgroundJobClient _jobs;

    public HangfireMessagingScheduler(IBackgroundJobClient jobs)
    {
        _jobs = jobs;
    }

    public void StartCampaign(Guid tenantId, Guid campaignId) =>
        _jobs.Enqueue<StartCampaignJob>(job => job.RunAsync(tenantId, campaignId, CancellationToken.None));
}

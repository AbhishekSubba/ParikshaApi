namespace Pariksha.Application.Abstractions;

/// <summary>
/// Asks for a campaign to be started as soon as possible, without waiting for the next per-minute run. The per-minute run is the safety
/// net behind it, so a scheduler that fails costs a minute, not a campaign.
/// </summary>
public interface IMessagingScheduler
{
    void StartCampaign(Guid tenantId, Guid campaignId);
}

/// <summary>Used when Hangfire is switched off: nothing runs in the background, so a campaign is started by whatever runs the worker.</summary>
public sealed class NoopMessagingScheduler : IMessagingScheduler
{
    public void StartCampaign(Guid tenantId, Guid campaignId)
    {
    }
}

namespace Pariksha.Application.Services;

/// <summary>
/// The background half of messaging: starting campaigns, sending what is queued, asking WhatsApp about templates, and clearing up after a
/// worker that stopped. Each method is safe to run twice at the same time (two servers, or a job that ran late): the database hands every
/// campaign and every message to one caller only.
/// </summary>
public interface IMessagingWorker
{
    /// <summary>Starts one campaign if its time has come. True when it started and queued messages.</summary>
    Task<bool> StartCampaignAsync(Guid tenantId, Guid campaignId, CancellationToken cancellationToken);

    /// <summary>Starts every campaign whose time has come. Returns how many started.</summary>
    Task<int> StartDueCampaignsAsync(CancellationToken cancellationToken);

    /// <summary>Sends queued messages, up to the limit of one run. Returns how many it handled (sent, failed or set for a later try).</summary>
    Task<int> DispatchAsync(CancellationToken cancellationToken);

    /// <summary>Sends new templates to WhatsApp and writes down its answers. Returns how many got an answer.</summary>
    Task<int> SyncTemplateReviewsAsync(CancellationToken cancellationToken);

    /// <summary>Puts back messages that a stopped worker left half sent. Returns how many were put back or given up.</summary>
    Task<int> UnlockStaleAsync(CancellationToken cancellationToken);
}

using Pariksha.Domain.Messaging;

namespace Pariksha.Application.Abstractions;

/// <summary>Templates, campaigns, the send queue, and what WhatsApp reports back. Every method is one stored routine.</summary>
public interface IMessagingRepository
{
    // ------------------------------------------------------------------ Templates

    /// <summary>The institute's templates. An institute that has none yet gets the default ones first.</summary>
    Task<IReadOnlyList<TemplateRecord>> ListTemplatesAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<TemplateRecord?> GetTemplateAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>ok, or NAME_TAKEN. A new template waits for WhatsApp.</summary>
    Task<TemplateWriteRecord> CreateTemplateAsync(Guid tenantId, Guid userId, string name, string body, IReadOnlyList<string> variables, CancellationToken cancellationToken);

    /// <summary>ok, NOT_FOUND, IN_REVIEW or NAME_TAKEN. A changed template goes back to WhatsApp.</summary>
    Task<TemplateWriteRecord> UpdateTemplateAsync(Guid tenantId, Guid id, string name, string body, IReadOnlyList<string> variables, CancellationToken cancellationToken);

    /// <summary>The templates that wait for WhatsApp's answer, for every institute.</summary>
    Task<IReadOnlyList<PendingTemplateRecord>> ListPendingTemplatesAsync(int limit, CancellationToken cancellationToken);

    /// <summary>Writes down the id WhatsApp gave. False when the template changed or already has an id.</summary>
    Task<bool> SetTemplateProviderIdAsync(Guid tenantId, Guid id, string body, string providerTemplateId, CancellationToken cancellationToken);

    /// <summary>Writes down WhatsApp's answer (approved or rejected). False when it is about an older submission.</summary>
    Task<bool> ReviewTemplateAsync(Guid tenantId, Guid id, string providerTemplateId, string status, string? reason, CancellationToken cancellationToken);

    // ------------------------------------------------------------------ Campaigns

    Task<IReadOnlyList<AudienceRecord>> ListAudiencesAsync(Guid tenantId, DateOnly today, CancellationToken cancellationToken);

    /// <summary>The latest 50 campaigns, a cancelled one left out.</summary>
    Task<IReadOnlyList<CampaignRecord>> ListCampaignsAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<CampaignRecord?> GetCampaignAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    Task<CampaignCreateRecord> CreateCampaignAsync(
        Guid tenantId,
        Guid userId,
        string name,
        Guid templateId,
        string audienceKey,
        string when,
        DateTimeOffset? scheduledAt,
        DateOnly today,
        CancellationToken cancellationToken);

    /// <summary>ok, NOT_FOUND, NOT_DRAFT or TEMPLATE_NOT_APPROVED.</summary>
    Task<string> LaunchCampaignAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    Task<CampaignCancelRecord> CancelCampaignAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>The campaigns whose time has come, for every institute.</summary>
    Task<IReadOnlyList<DueCampaignRecord>> ListDueCampaignsAsync(int limit, CancellationToken cancellationToken);

    /// <summary>Takes the campaign and queues a message for each person. Safe to call twice: the second call finds nothing due.</summary>
    Task<CampaignStartRecord> StartCampaignAsync(Guid tenantId, Guid id, DateOnly today, CancellationToken cancellationToken);

    // ------------------------------------------------------------------ The send queue

    /// <summary>Takes up to <paramref name="limit"/> queued messages whose time has come, for every institute.</summary>
    Task<IReadOnlyList<ClaimedMessageRecord>> ClaimMessagesAsync(int limit, string worker, CancellationToken cancellationToken);

    /// <summary>Writes down what happened to a message (see <see cref="MessageOutcomes"/>). False when it was no longer being sent.</summary>
    Task<bool> FinishMessageAsync(Guid id, string outcome, string? providerMessageId, string? error, DateTimeOffset? retryAt, CancellationToken cancellationToken);

    /// <summary>Puts back messages a stopped worker left half sent, or fails them after too many tries. Returns how many.</summary>
    Task<int> UnlockStaleMessagesAsync(int minutes, int maxAttempts, CancellationToken cancellationToken);

    // ------------------------------------------------------------------ One-off messages

    Task<PreparedMessageRecord> PrepareLeadMessageAsync(Guid tenantId, Guid leadId, Guid templateId, CancellationToken cancellationToken);

    Task<PreparedMessageRecord> PrepareFeeReminderAsync(Guid tenantId, Guid studentId, CancellationToken cancellationToken);

    /// <summary>
    /// Writes down a message that was sent at once. For a lead it also writes the "whatsapp-sent" line on the timeline, in the same step.
    /// </summary>
    Task<RecordedMessageRecord> RecordMessageAsync(
        Guid tenantId,
        Guid userId,
        string userName,
        string kind,
        Guid templateId,
        string templateName,
        Guid? leadId,
        Guid? studentId,
        string toPhone,
        string body,
        string variablesJson,
        string providerMessageId,
        bool delivered,
        CancellationToken cancellationToken);

    // ------------------------------------------------------------------ What WhatsApp reports back

    /// <summary>ok, UNKNOWN_MESSAGE or IGNORED.</summary>
    Task<string> ApplyDeliveryReportAsync(Guid tenantId, string providerMessageId, string status, DateTimeOffset? at, string? error, CancellationToken cancellationToken);

    Task<ReplyApplyRecord> ApplyReplyAsync(Guid tenantId, string? providerEventId, string fromPhone, string body, DateTimeOffset? receivedAt, bool stop, CancellationToken cancellationToken);
}

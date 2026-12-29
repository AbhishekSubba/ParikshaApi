using Pariksha.Application.Abstractions;
using Pariksha.Domain.Messaging;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class MessagingRepository : IMessagingRepository
{
    private readonly IDbExecutor _db;

    public MessagingRepository(IDbExecutor db)
    {
        _db = db;
    }

    // ------------------------------------------------------------------ Templates

    public Task<IReadOnlyList<TemplateRecord>> ListTemplatesAsync(Guid tenantId, CancellationToken cancellationToken) =>
        _db.QueryAsync<TemplateRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_templates_list",
            new { tenantId },
            cancellationToken);

    public Task<TemplateRecord?> GetTemplateAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<TemplateRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_templates_get",
            new { tenantId, id },
            cancellationToken);

    public async Task<TemplateWriteRecord> CreateTemplateAsync(Guid tenantId, Guid userId, string name, string body, IReadOnlyList<string> variables, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<TemplateWriteRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_templates_create",
            new { tenantId, userId, name, body, variables = variables.ToArray() },
            cancellationToken) ?? throw new InvalidOperationException("fn_wa_templates_create returned no row.");

    public async Task<TemplateWriteRecord> UpdateTemplateAsync(Guid tenantId, Guid id, string name, string body, IReadOnlyList<string> variables, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<TemplateWriteRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_templates_update",
            new { tenantId, id, name, body, variables = variables.ToArray() },
            cancellationToken) ?? throw new InvalidOperationException("fn_wa_templates_update returned no row.");

    public Task<IReadOnlyList<PendingTemplateRecord>> ListPendingTemplatesAsync(int limit, CancellationToken cancellationToken) =>
        _db.QueryAsync<PendingTemplateRecord>(
            DbScope.Platform,
            "fn_wa_templates_pending",
            new { limit },
            cancellationToken);

    public Task<bool> SetTemplateProviderIdAsync(Guid tenantId, Guid id, string body, string providerTemplateId, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(
            DbScope.ForTenant(tenantId),
            "fn_wa_templates_set_provider",
            new { tenantId, id, body, providerTemplateId },
            cancellationToken);

    public Task<bool> ReviewTemplateAsync(Guid tenantId, Guid id, string providerTemplateId, string status, string? reason, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(
            DbScope.ForTenant(tenantId),
            "fn_wa_templates_review",
            new { tenantId, id, providerTemplateId, status, reason },
            cancellationToken);

    // ------------------------------------------------------------------ Campaigns

    public Task<IReadOnlyList<AudienceRecord>> ListAudiencesAsync(Guid tenantId, DateOnly today, CancellationToken cancellationToken) =>
        _db.QueryAsync<AudienceRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_audiences",
            new { tenantId, today },
            cancellationToken);

    public Task<IReadOnlyList<CampaignRecord>> ListCampaignsAsync(Guid tenantId, CancellationToken cancellationToken) =>
        _db.QueryAsync<CampaignRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_campaigns_list",
            new { tenantId },
            cancellationToken);

    public Task<CampaignRecord?> GetCampaignAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<CampaignRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_campaigns_list",
            new { tenantId, id },
            cancellationToken);

    public async Task<CampaignCreateRecord> CreateCampaignAsync(
        Guid tenantId,
        Guid userId,
        string name,
        Guid templateId,
        string audienceKey,
        string when,
        DateTimeOffset? scheduledAt,
        DateOnly today,
        CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<CampaignCreateRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_campaigns_create",
            new { tenantId, userId, name, templateId, audienceKey, when, scheduledAt, today },
            cancellationToken) ?? throw new InvalidOperationException("fn_wa_campaigns_create returned no row.");

    public Task<string> LaunchCampaignAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_wa_campaigns_launch",
            new { tenantId, id },
            cancellationToken);

    public async Task<CampaignCancelRecord> CancelCampaignAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<CampaignCancelRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_campaigns_cancel",
            new { tenantId, id },
            cancellationToken) ?? throw new InvalidOperationException("fn_wa_campaigns_cancel returned no row.");

    public Task<IReadOnlyList<DueCampaignRecord>> ListDueCampaignsAsync(int limit, CancellationToken cancellationToken) =>
        _db.QueryAsync<DueCampaignRecord>(
            DbScope.Platform,
            "fn_wa_campaigns_due",
            new { limit },
            cancellationToken);

    public async Task<CampaignStartRecord> StartCampaignAsync(Guid tenantId, Guid id, DateOnly today, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<CampaignStartRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_campaigns_start",
            new { tenantId, id, today },
            cancellationToken) ?? throw new InvalidOperationException("fn_wa_campaigns_start returned no row.");

    // ------------------------------------------------------------------ The send queue

    public Task<IReadOnlyList<ClaimedMessageRecord>> ClaimMessagesAsync(int limit, string worker, CancellationToken cancellationToken) =>
        _db.QueryAsync<ClaimedMessageRecord>(
            DbScope.Platform,
            "fn_wa_messages_claim",
            new { limit, worker },
            cancellationToken);

    public Task<bool> FinishMessageAsync(Guid id, string outcome, string? providerMessageId, string? error, DateTimeOffset? retryAt, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(
            DbScope.Platform,
            "fn_wa_messages_finish",
            new { id, outcome, providerMessageId, error, retryAt },
            cancellationToken);

    public Task<int> UnlockStaleMessagesAsync(int minutes, int maxAttempts, CancellationToken cancellationToken) =>
        _db.ScalarAsync<int>(
            DbScope.Platform,
            "fn_wa_messages_unlock_stale",
            new { minutes, maxAttempts },
            cancellationToken);

    // ------------------------------------------------------------------ One-off messages

    public async Task<PreparedMessageRecord> PrepareLeadMessageAsync(Guid tenantId, Guid leadId, Guid templateId, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<PreparedMessageRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_prepare_lead",
            new { tenantId, leadId, templateId },
            cancellationToken) ?? throw new InvalidOperationException("fn_wa_prepare_lead returned no row.");

    public async Task<PreparedMessageRecord> PrepareFeeReminderAsync(Guid tenantId, Guid studentId, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<PreparedMessageRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_prepare_fee_reminder",
            new { tenantId, studentId },
            cancellationToken) ?? throw new InvalidOperationException("fn_wa_prepare_fee_reminder returned no row.");

    public async Task<RecordedMessageRecord> RecordMessageAsync(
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
        CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<RecordedMessageRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_messages_record",
            new { tenantId, userId, userName, kind, templateId, templateName, leadId, studentId, toPhone, body, variables = variablesJson, providerMessageId, delivered },
            cancellationToken) ?? throw new InvalidOperationException("fn_wa_messages_record returned no row.");

    // ------------------------------------------------------------------ What WhatsApp reports back

    public Task<string> ApplyDeliveryReportAsync(Guid tenantId, string providerMessageId, string status, DateTimeOffset? at, string? error, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_wa_status_apply",
            new { tenantId, providerMessageId, status, at, error },
            cancellationToken);

    public async Task<ReplyApplyRecord> ApplyReplyAsync(Guid tenantId, string? providerEventId, string fromPhone, string body, DateTimeOffset? receivedAt, bool stop, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<ReplyApplyRecord>(
            DbScope.ForTenant(tenantId),
            "fn_wa_reply_apply",
            new { tenantId, providerEventId, fromPhone, body, receivedAt, stop },
            cancellationToken) ?? throw new InvalidOperationException("fn_wa_reply_apply returned no row.");
}

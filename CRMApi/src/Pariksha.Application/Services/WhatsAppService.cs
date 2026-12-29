using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Messaging;

namespace Pariksha.Application.Services;

public sealed class WhatsAppService : IWhatsAppService
{
    private readonly IMessagingRepository _messages;
    private readonly IMessagingScheduler _scheduler;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<SaveTemplateRequest> _templateValidator;
    private readonly IValidator<CreateCampaignRequest> _campaignValidator;

    public WhatsAppService(
        IMessagingRepository messages,
        IMessagingScheduler scheduler,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<SaveTemplateRequest> templateValidator,
        IValidator<CreateCampaignRequest> campaignValidator)
    {
        _messages = messages;
        _scheduler = scheduler;
        _currentUser = currentUser;
        _clock = clock;
        _templateValidator = templateValidator;
        _campaignValidator = campaignValidator;
    }

    public async Task<Result<WhatsAppOverviewDto>> GetOverviewAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var today = IndiaTime.Today(_clock.UtcNow);
        var templates = await _messages.ListTemplatesAsync(tenantId, cancellationToken);
        var campaigns = await _messages.ListCampaignsAsync(tenantId, cancellationToken);
        var audiences = await _messages.ListAudiencesAsync(tenantId, today, cancellationToken);

        return new WhatsAppOverviewDto
        {
            Templates = templates.Select(template => template.ToDto()).ToList(),
            Campaigns = campaigns.Select(campaign => campaign.ToDto()).ToList(),
            Audiences = audiences.Select(audience => audience.ToDto()).ToList(),
        };
    }

    public async Task<Result<WhatsAppTemplateDto>> CreateTemplateAsync(SaveTemplateRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = Clean(request);
        if (await _templateValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var written = await _messages.CreateTemplateAsync(
            tenantId, userId, request.Name, request.Body, TemplateRules.ExtractVariables(request.Body), cancellationToken);

        if (written.Code == "NAME_TAKEN")
        {
            return Errors.TemplateNameTaken;
        }

        if (written is not { Code: "ok", Id: { } id })
        {
            throw new InvalidOperationException($"fn_wa_templates_create answered '{written.Code}'.");
        }

        return await ReadTemplateAsync(tenantId, id, cancellationToken);
    }

    public async Task<Result<WhatsAppTemplateDto>> UpdateTemplateAsync(Guid id, SaveTemplateRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        request = Clean(request);
        if (await _templateValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var written = await _messages.UpdateTemplateAsync(
            tenantId, id, request.Name, request.Body, TemplateRules.ExtractVariables(request.Body), cancellationToken);

        switch (written.Code)
        {
            case "ok":
                return await ReadTemplateAsync(tenantId, id, cancellationToken);
            case "NOT_FOUND":
                return Errors.TemplateNotFound;
            case "IN_REVIEW":
                return Errors.TemplateInReview;
            case "NAME_TAKEN":
                return Errors.TemplateNameTaken;
            default:
                throw new InvalidOperationException($"fn_wa_templates_update answered '{written.Code}'.");
        }
    }

    public async Task<Result<CampaignDto>> CreateCampaignAsync(CreateCampaignRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new CreateCampaignRequest()) with
        {
            Name = (request?.Name ?? string.Empty).Trim(),
            Audience = NormaliseAudience(request?.Audience),
            When = (request?.When ?? string.Empty).Trim().ToLowerInvariant(),
        };

        if (await _campaignValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        DateTimeOffset? scheduledAt = null;
        if (request.When == CampaignTimings.Later)
        {
            if (!IndiaTime.TryParseDateTime(request.ScheduledAt, out var parsed))
            {
                return Errors.ValidationField("scheduledAt", "Choose the day and time it should go out.");
            }

            var now = _clock.UtcNow;
            if (parsed < now + CampaignTimings.MinimumLead)
            {
                return Errors.ValidationField("scheduledAt", "Choose a time at least 5 minutes from now.");
            }

            if (parsed > now + CampaignTimings.MaximumLead)
            {
                return Errors.ValidationField("scheduledAt", "Choose a time within the next 6 months.");
            }

            scheduledAt = parsed;
        }

        var today = IndiaTime.Today(_clock.UtcNow);
        var created = await _messages.CreateCampaignAsync(
            tenantId, userId, request.Name, request.TemplateId, request.Audience, request.When, scheduledAt, today, cancellationToken);

        switch (created.Code)
        {
            case "ok":
                break;
            case "TEMPLATE_NOT_FOUND":
                return Errors.TemplateNotFound;
            case "TEMPLATE_NOT_APPROVED":
                return Errors.TemplateNotApproved;
            case "AUDIENCE_NOT_FOUND":
                return Errors.ValidationField("audience", "Choose a group from the list.");
            case "NOBODY_OPTED_IN":
                return Errors.ValidationField("audience", "Nobody in this group has agreed to WhatsApp messages.");
            default:
                throw new InvalidOperationException($"fn_wa_campaigns_create answered '{created.Code}'.");
        }

        var id = created.Id ?? throw new InvalidOperationException("fn_wa_campaigns_create returned no id.");
        if (request.When == CampaignTimings.Now)
        {
            _scheduler.StartCampaign(tenantId, id);
        }

        return await ReadCampaignAsync(tenantId, id, cancellationToken);
    }

    public async Task<Result<CampaignDto>> LaunchCampaignAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var code = await _messages.LaunchCampaignAsync(tenantId, id, cancellationToken);
        switch (code)
        {
            case "ok":
                _scheduler.StartCampaign(tenantId, id);
                return await ReadCampaignAsync(tenantId, id, cancellationToken);
            case "NOT_FOUND":
                return Errors.CampaignNotFound;
            case "NOT_DRAFT":
                return Errors.CampaignNotDraft;
            case "TEMPLATE_NOT_APPROVED":
                return Errors.TemplateNotApproved;
            default:
                throw new InvalidOperationException($"fn_wa_campaigns_launch answered '{code}'.");
        }
    }

    public async Task<Result> CancelCampaignAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var cancelled = await _messages.CancelCampaignAsync(tenantId, id, cancellationToken);
        return cancelled.Code switch
        {
            "ok" => Result.Success(),
            "NOT_FOUND" => Errors.CampaignNotFound,
            "ALREADY_SENT" => Errors.CampaignAlreadySent,
            _ => throw new InvalidOperationException($"fn_wa_campaigns_cancel answered '{cancelled.Code}'."),
        };
    }

    private async Task<Result<WhatsAppTemplateDto>> ReadTemplateAsync(Guid tenantId, Guid id, CancellationToken cancellationToken)
    {
        var template = await _messages.GetTemplateAsync(tenantId, id, cancellationToken);
        return template is null ? Errors.TemplateNotFound : template.ToDto();
    }

    private async Task<Result<CampaignDto>> ReadCampaignAsync(Guid tenantId, Guid id, CancellationToken cancellationToken)
    {
        var campaign = await _messages.GetCampaignAsync(tenantId, id, cancellationToken);
        return campaign is null ? Errors.CampaignNotFound : campaign.ToDto();
    }

    private static SaveTemplateRequest Clean(SaveTemplateRequest? request) =>
        new()
        {
            Name = (request?.Name ?? string.Empty).Trim(),
            Body = (request?.Body ?? string.Empty).Trim(),
        };

    /// <summary>"Batch:ABC…" and "batch:abc…" are the same group. The key is stored in the form the database checks.</summary>
    private static string NormaliseAudience(string? audience)
    {
        var key = (audience ?? string.Empty).Trim().ToLowerInvariant();
        return AudienceKeys.TryGetBatchId(key, out var batchId) ? AudienceKeys.ForBatch(batchId) : key;
    }
}

using Pariksha.Application.Dtos;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Messaging;

namespace Pariksha.Application.Mapping;

/// <summary>Records from the database into what the React app reads. Written by hand: each one changes a name or hides a detail.</summary>
public static class MessagingMappers
{
    public static WhatsAppTemplateDto ToDto(this TemplateRecord template) => new()
    {
        Id = template.Id,
        Name = template.Name,
        Body = template.Body,
        Variables = template.Variables,
        Status = template.Status,
        UsedCount = template.UsedCount,
        SubmittedOn = template.SubmittedOn,
        RejectionReason = template.Status == TemplateStatuses.Rejected ? template.RejectionReason : null,
        SuggestedAudience = template.SuggestedAudience,
    };

    public static CampaignDto ToDto(this CampaignRecord campaign)
    {
        var status = CampaignStatuses.ToApi(campaign.Status);
        var hasGoneOut = status == CampaignStatuses.Sent;

        return new CampaignDto
        {
            Id = campaign.Id,
            Name = campaign.Name,
            TemplateId = campaign.TemplateId,
            TemplateName = campaign.TemplateName,
            AudienceKey = campaign.AudienceKey,
            AudienceName = campaign.AudienceName,
            Recipients = campaign.Recipients,
            ScheduledAt = campaign.ScheduledAt,
            Delivered = hasGoneOut ? campaign.Delivered : null,
            Read = hasGoneOut ? campaign.Read : null,
            Replied = hasGoneOut ? campaign.Replied : null,
            Sent = hasGoneOut ? campaign.Sent : null,
            Failed = hasGoneOut ? campaign.Failed : null,
            Skipped = hasGoneOut ? campaign.Skipped : null,
            Status = status,
        };
    }

    public static AudienceOptionDto ToDto(this AudienceRecord audience) => new()
    {
        Key = audience.Key,
        Name = audience.Name,
        Recipients = audience.Recipients,
        Skipped = audience.Skipped,
    };

    /// <summary>The "whatsapp-sent" line a message to a lead wrote on the timeline.</summary>
    public static LeadEventRecord? ToLeadEvent(this RecordedMessageRecord recorded) =>
        recorded is { EventId: { } id, LeadId: { } leadId, Code: { } code, At: { } at }
            ? new LeadEventRecord
            {
                Id = id,
                LeadId = leadId,
                Code = code,
                Params = recorded.Params ?? "{}",
                Body = recorded.Body,
                At = at,
                ByName = recorded.ByName ?? string.Empty,
            }
            : null;
}

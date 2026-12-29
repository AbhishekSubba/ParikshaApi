using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

// WhatsApp: templates, campaigns, the groups a campaign can go to, and one-off messages. The shapes of the React app's types/whatsapp.ts.

public sealed record WhatsAppTemplateDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;

    /// <summary>Variables are written in square brackets: "Hello [Student name]".</summary>
    public string Body { get; init; } = string.Empty;

    /// <summary>The variables of the body, in the order they appear.</summary>
    public IReadOnlyList<string> Variables { get; init; } = [];

    /// <summary>approved, in-review or rejected. Only an approved template can be sent.</summary>
    public string Status { get; init; } = string.Empty;

    /// <summary>How many campaigns and one-off messages used it.</summary>
    public int UsedCount { get; init; }

    /// <summary>The day it was sent for approval.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? SubmittedOn { get; init; }

    /// <summary>The reason WhatsApp gave when it said no.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RejectionReason { get; init; }

    /// <summary>Who the message is usually for: overdue-fees or all-students.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SuggestedAudience { get; init; }
}

/// <summary>POST /crm/whatsapp/templates and PUT /crm/whatsapp/templates/{id}</summary>
public sealed record SaveTemplateRequest
{
    public string Name { get; init; } = string.Empty;
    public string Body { get; init; } = string.Empty;
}

public sealed record CampaignDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public Guid TemplateId { get; init; }
    public string TemplateName { get; init; } = string.Empty;

    /// <summary>overdue-fees, all-students or batch:&lt;id&gt;.</summary>
    public string AudienceKey { get; init; } = string.Empty;

    /// <summary>The batch name, when the audience is one batch.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AudienceName { get; init; }

    /// <summary>How many people it goes to: the people who agreed, as counted when it was made or, once it started, as queued.</summary>
    public int Recipients { get; init; }

    /// <summary>When it went out, or when it will.</summary>
    public DateTimeOffset ScheduledAt { get; init; }

    /// <summary>The numbers below are filled in once it has gone out, and keep growing as WhatsApp reports back.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Delivered { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Read { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Replied { get; init; }

    /// <summary>Messages WhatsApp took.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Sent { get; init; }

    /// <summary>Messages that could not be sent after trying again.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Failed { get; init; }

    /// <summary>People left out because the template needs a detail they do not have.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Skipped { get; init; }

    /// <summary>sent, scheduled or draft.</summary>
    public string Status { get; init; } = string.Empty;
}

/// <summary>A group a campaign can go to. Only those who agreed to WhatsApp are counted in <see cref="Recipients"/>.</summary>
public sealed record AudienceOptionDto
{
    public string Key { get; init; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    public int Recipients { get; init; }

    /// <summary>Students in the group who did not agree, so they are skipped.</summary>
    public int Skipped { get; init; }
}

/// <summary>GET /crm/whatsapp</summary>
public sealed record WhatsAppOverviewDto
{
    public IReadOnlyList<WhatsAppTemplateDto> Templates { get; init; } = [];
    public IReadOnlyList<CampaignDto> Campaigns { get; init; } = [];
    public IReadOnlyList<AudienceOptionDto> Audiences { get; init; } = [];
}

/// <summary>POST /crm/whatsapp/campaigns</summary>
public sealed record CreateCampaignRequest
{
    public string Name { get; init; } = string.Empty;
    public Guid TemplateId { get; init; }

    /// <summary>overdue-fees, all-students or batch:&lt;id&gt;.</summary>
    public string Audience { get; init; } = string.Empty;

    /// <summary>now, later or draft.</summary>
    public string When { get; init; } = string.Empty;

    /// <summary>Required when <see cref="When"/> is "later". "2026-12-06T09:00" means 9 am in India; a value with a Z or an offset is taken as given.</summary>
    public string? ScheduledAt { get; init; }
}

/// <summary>POST /crm/leads/{id}/whatsapp</summary>
public sealed record SendLeadWhatsAppRequest
{
    public Guid TemplateId { get; init; }
}

/// <summary>POST /crm/fees/{studentId}/reminder: what was sent, so the screen can show it.</summary>
public sealed record ReminderResultDto
{
    public string StudentName { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}

// ------------------------------------------------------------------ Reports from WhatsApp

/// <summary>
/// POST /webhooks/whatsapp/{slug}: what the provider tells us. The body is signed with the shared secret in the X-Pariksha-Signature header.
/// </summary>
public sealed record WhatsAppWebhookPayload
{
    public IReadOnlyList<WhatsAppWebhookEvent>? Events { get; init; }
}

public sealed record WhatsAppWebhookEvent
{
    /// <summary>status (delivered, read or failed for a message we sent) or reply (a family wrote back).</summary>
    public string Type { get; init; } = string.Empty;

    /// <summary>Provider's id for this report, so the same one twice is stored once. For replies.</summary>
    public string? Id { get; init; }

    /// <summary>For a status: WhatsApp's id for the message we sent.</summary>
    public string? ProviderMessageId { get; init; }

    /// <summary>For a status: delivered, read or failed.</summary>
    public string? Status { get; init; }

    /// <summary>For a failed status: why.</summary>
    public string? Error { get; init; }

    /// <summary>For a reply: the phone number it came from.</summary>
    public string? From { get; init; }

    /// <summary>For a reply: what was written.</summary>
    public string? Text { get; init; }

    /// <summary>When it happened. The time of the call when left out.</summary>
    public DateTimeOffset? At { get; init; }
}

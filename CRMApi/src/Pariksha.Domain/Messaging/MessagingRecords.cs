namespace Pariksha.Domain.Messaging;

// What the database returns for WhatsApp messaging. Each class matches one routine's columns, in snake_case there and PascalCase here.
// Nothing in this file is sent to the browser as it is: the Application layer turns each one into a DTO.

/// <summary>A template. From fn_wa_templates_list and fn_wa_templates_get.</summary>
public sealed class TemplateRecord
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Body { get; init; } = string.Empty;
    public string[] Variables { get; init; } = [];
    public string Status { get; init; } = TemplateStatuses.InReview;
    public string? Purpose { get; init; }
    public string? SuggestedAudience { get; init; }
    public int UsedCount { get; init; }
    public DateOnly? SubmittedOn { get; init; }
    public string? RejectionReason { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>The answer of fn_wa_templates_create and fn_wa_templates_update. Code is ok, NAME_TAKEN, NOT_FOUND or IN_REVIEW.</summary>
public sealed class TemplateWriteRecord
{
    public string Code { get; init; } = string.Empty;
    public Guid? Id { get; init; }
}

/// <summary>A template that waits for WhatsApp, for any institute. From fn_wa_templates_pending.</summary>
public sealed class PendingTemplateRecord
{
    public Guid TenantId { get; init; }

    /// <summary>The id of the platform's own row, as the database names it.</summary>
    public Guid PlatformId { init => TenantId = value; }

    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Body { get; init; } = string.Empty;
    public string? ProviderTemplateId { get; init; }
    public DateTimeOffset SubmittedAt { get; init; }
}

/// <summary>A campaign with the numbers from its messages. From fn_wa_campaigns_list. Status is the database's.</summary>
public sealed class CampaignRecord
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public Guid TemplateId { get; init; }
    public string TemplateName { get; init; } = string.Empty;
    public string AudienceKey { get; init; } = string.Empty;
    public string? AudienceName { get; init; }
    public string Status { get; init; } = CampaignStatuses.Draft;
    public DateTimeOffset ScheduledAt { get; init; }
    public int Recipients { get; init; }
    public int Sent { get; init; }
    public int Delivered { get; init; }
    public int Read { get; init; }
    public int Replied { get; init; }
    public int Failed { get; init; }
    public int Skipped { get; init; }
}

/// <summary>The answer of fn_wa_campaigns_create. Code is ok, TEMPLATE_NOT_FOUND, TEMPLATE_NOT_APPROVED, AUDIENCE_NOT_FOUND or NOBODY_OPTED_IN.</summary>
public sealed class CampaignCreateRecord
{
    public string Code { get; init; } = string.Empty;
    public Guid? Id { get; init; }
    public int Recipients { get; init; }
}

/// <summary>The answer of fn_wa_campaigns_start. Code is ok, NOT_DUE, TEMPLATE_IN_REVIEW or TEMPLATE_UNAVAILABLE.</summary>
public sealed class CampaignStartRecord
{
    public string Code { get; init; } = string.Empty;
    public int Queued { get; init; }
    public int Skipped { get; init; }
}

/// <summary>The answer of fn_wa_campaigns_cancel. Code is ok, NOT_FOUND or ALREADY_SENT.</summary>
public sealed class CampaignCancelRecord
{
    public string Code { get; init; } = string.Empty;
    public int Stopped { get; init; }
}

/// <summary>A campaign whose time has come. From fn_wa_campaigns_due.</summary>
public sealed class DueCampaignRecord
{
    public Guid TenantId { get; init; }

    /// <summary>The id of the platform's own row, as the database names it.</summary>
    public Guid PlatformId { init => TenantId = value; }

    public Guid Id { get; init; }
}

/// <summary>A group a campaign can go to. From fn_wa_audiences.</summary>
public sealed class AudienceRecord
{
    public string Key { get; init; } = string.Empty;
    public string? Name { get; init; }
    public int Recipients { get; init; }
    public int Skipped { get; init; }
}

/// <summary>A message the worker took from the queue. From fn_wa_messages_claim. Variables is a json object kept as text.</summary>
public sealed class ClaimedMessageRecord
{
    public Guid Id { get; init; }
    public Guid TenantId { get; init; }

    /// <summary>The id of the platform's own row, as the database names it.</summary>
    public Guid PlatformId { init => TenantId = value; }

    public Guid TemplateId { get; init; }
    public string TemplateName { get; init; } = string.Empty;
    public string? ProviderTemplateId { get; init; }
    public string ToPhone { get; init; } = string.Empty;
    public string Body { get; init; } = string.Empty;
    public string Variables { get; init; } = "{}";
    public int Attempts { get; init; }
}

/// <summary>
/// A message to one lead or one student, ready to send. From fn_wa_prepare_lead and fn_wa_prepare_fee_reminder. Code is ok or a reason
/// (see the routines); the other columns are filled as far as the routine got. Missing lists the details a template needs that
/// the person does not have.
/// </summary>
public sealed class PreparedMessageRecord
{
    public string Code { get; init; } = string.Empty;
    public Guid? TemplateId { get; init; }
    public string? TemplateName { get; init; }
    public string? ProviderTemplateId { get; init; }
    public string? RecipientName { get; init; }
    public string? ToPhone { get; init; }
    public string? Body { get; init; }
    public string? Variables { get; init; }
    public string[]? Missing { get; init; }
}

/// <summary>A message written down after it was sent at once, with the timeline line when it was to a lead. From fn_wa_messages_record.</summary>
public sealed class RecordedMessageRecord
{
    public Guid MessageId { get; init; }
    public Guid? EventId { get; init; }
    public Guid? LeadId { get; init; }
    public string? Code { get; init; }
    public string? Params { get; init; }
    public string? Body { get; init; }
    public DateTimeOffset? At { get; init; }
    public string? ByName { get; init; }
}

/// <summary>The answer of fn_wa_reply_apply. Code is ok, DUPLICATE or INVALID_PHONE.</summary>
public sealed class ReplyApplyRecord
{
    public string Code { get; init; } = string.Empty;
    public bool OptedOut { get; init; }
}

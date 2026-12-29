using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

// Leads, follow-ups and the timeline. The shapes of the React app's types/crm.ts.

/// <summary>What the student is preparing for.</summary>
public sealed record LeadInterestDto
{
    /// <summary>The exam code, for example "jee-main".</summary>
    public string ProgramId { get; init; } = string.Empty;

    /// <summary>Null for exams that run every year, such as SSC CGL.</summary>
    public int? TargetYear { get; init; }

    public string Level { get; init; } = string.Empty;
}

public sealed record QuoteInstalmentDto
{
    public int No { get; init; }
    public decimal Amount { get; init; }

    /// <summary>Null for the payment at admission.</summary>
    public DateOnly? DueOn { get; init; }
}

public sealed record FeeQuoteDto
{
    public decimal CourseFee { get; init; }
    public decimal ScholarshipPercent { get; init; }

    /// <summary>The course fee after the scholarship.</summary>
    public decimal Payable { get; init; }

    public decimal AdmissionPayment { get; init; }
    public int InstalmentCount { get; init; }
    public IReadOnlyList<QuoteInstalmentDto> Schedule { get; init; } = [];
}

/// <summary>A lead on the board or in the table. The phone number is always hidden here.</summary>
public record LeadSummaryDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;

    /// <summary>For example "98•••• 3210". The full number comes from the reveal call.</summary>
    public string PhoneMasked { get; init; } = string.Empty;

    public LeadInterestDto Interest { get; init; } = new();

    /// <summary>The exam family: jee, neet, upsc, ssc or banking.</summary>
    public string Exam { get; init; } = string.Empty;

    public string Source { get; init; } = string.Empty;
    public string Stage { get; init; } = string.Empty;

    /// <summary>The fee after the scholarship.</summary>
    public decimal Payable { get; init; }

    public Guid CounsellorId { get; init; }
    public string CounsellorName { get; init; } = string.Empty;
    public DateTimeOffset? NextFollowUpAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LostReason { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LostNote { get; init; }
}

public sealed record LeadCountsDto
{
    /// <summary>Every stage is present, so the board can show a zero.</summary>
    public IReadOnlyDictionary<string, int> ByStage { get; init; } = new Dictionary<string, int>();

    public int Open { get; init; }

    /// <summary>What the open leads would pay if they all joined.</summary>
    public decimal PotentialFees { get; init; }

    /// <summary>Leads whose next follow-up is due today or already late.</summary>
    public int FollowUpDue { get; init; }
}

public sealed record LeadListDto
{
    public IReadOnlyList<LeadSummaryDto> Items { get; init; } = [];
    public LeadCountsDto Counts { get; init; } = new();
}

/// <summary>The query string of GET /crm/leads.</summary>
public sealed class LeadQuery
{
    public string? Search { get; set; }
    public Guid? CounsellorId { get; set; }

    /// <summary>The exam family.</summary>
    public string? Exam { get; set; }

    public string? Source { get; set; }
    public bool? FollowUpDue { get; set; }
}

/// <summary>GET /crm/leads/{id}</summary>
public sealed record LeadDetailDto : LeadSummaryDto
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Email { get; init; }

    public string City { get; init; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ParentName { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PreferredBatch { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ReferredBy { get; init; }

    public bool WhatsappOptIn { get; init; }
    public FeeQuoteDto Quote { get; init; } = new();

    /// <summary>The nearest follow-up that is still open, or null.</summary>
    public FollowUpDto? NextFollowUp { get; init; }

    /// <summary>For an admitted lead: the student account that was made.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? StudentId { get; init; }
}

/// <summary>POST /crm/leads</summary>
public sealed record CreateLeadRequest
{
    public string Name { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string? City { get; init; }
    public string? ParentName { get; init; }
    public string ProgramId { get; init; } = string.Empty;
    public string Level { get; init; } = string.Empty;
    public int? TargetYear { get; init; }
    public string Source { get; init; } = string.Empty;
    public string? ReferredBy { get; init; }
    public string? PreferredBatch { get; init; }
    public Guid CounsellorId { get; init; }
    public decimal CourseFee { get; init; }
    public bool WhatsappOptIn { get; init; }

    /// <summary>"2026-12-05T16:00" in Indian time, or empty for no follow-up yet.</summary>
    public string? FollowUpAt { get; init; }
}

/// <summary>PUT /crm/leads/{id}/stage. A lead that is moved to "admitted" becomes a student: the Gmail on the lead is needed.</summary>
public sealed record MoveLeadRequest
{
    public string Stage { get; init; } = string.Empty;

    /// <summary>Required when the stage is "lost".</summary>
    public string? LostReason { get; init; }

    public string? LostNote { get; init; }

    /// <summary>For "admitted": the batch the student joins. Optional.</summary>
    public Guid? BatchId { get; init; }
}

/// <summary>PUT /crm/leads/{id}/quote</summary>
public sealed record UpdateQuoteRequest
{
    public decimal CourseFee { get; init; }
    public decimal ScholarshipPercent { get; init; }
    public decimal AdmissionPayment { get; init; }
    public int InstalmentCount { get; init; }
}

public sealed record RevealPhoneDto
{
    public string Phone { get; init; } = string.Empty;
}

public sealed record CounsellorDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
}

// ------------------------------------------------------------------ Timeline

/// <summary>One line of a lead's timeline. The title is not stored: the screen writes it from the code and the details.</summary>
public sealed record LeadEventDto
{
    public Guid Id { get; init; }
    public Guid LeadId { get; init; }
    public string Code { get; init; } = string.Empty;

    /// <summary>Strings and numbers, depending on the code. For example from and to for stage-changed.</summary>
    public IReadOnlyDictionary<string, object> Params { get; init; } = new Dictionary<string, object>();

    /// <summary>What the staff member wrote, for a note or a call.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Text { get; init; }

    public DateTimeOffset At { get; init; }
    public string ByName { get; init; } = string.Empty;
}

/// <summary>POST /crm/leads/{id}/events: a note or a call log.</summary>
public sealed record AddLeadEventRequest
{
    /// <summary>note or call.</summary>
    public string Kind { get; init; } = string.Empty;

    public string Text { get; init; } = string.Empty;

    /// <summary>For a call: spoke, no-answer, busy or wrong-number.</summary>
    public string? Outcome { get; init; }

    /// <summary>For a call: how long it was.</summary>
    public int? Minutes { get; init; }
}

// ------------------------------------------------------------------ Follow-ups

public sealed record FollowUpDto
{
    public Guid Id { get; init; }
    public Guid LeadId { get; init; }
    public string LeadName { get; init; } = string.Empty;
    public LeadInterestDto Interest { get; init; } = new();
    public string Kind { get; init; } = string.Empty;
    public DateTimeOffset DueAt { get; init; }
    public string Note { get; init; } = string.Empty;
    public bool Done { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? DoneAt { get; init; }

    public Guid CounsellorId { get; init; }
    public string CounsellorName { get; init; } = string.Empty;
}

/// <summary>The query string of GET /crm/follow-ups.</summary>
public sealed class FollowUpQuery
{
    /// <summary>Monday of the week to show, "2026-11-30". The current week when left out.</summary>
    public DateOnly? WeekStart { get; set; }

    /// <summary>Leave out for every counsellor.</summary>
    public Guid? CounsellorId { get; set; }
}

public sealed record FollowUpCountsDto
{
    public int Overdue { get; init; }
    public int DueToday { get; init; }
    public int ThisWeek { get; init; }
}

public sealed record FollowUpBoardDto
{
    public DateOnly WeekStart { get; init; }
    public DateOnly WeekEnd { get; init; }

    /// <summary>Every follow-up in the week, done or not, oldest first.</summary>
    public IReadOnlyList<FollowUpDto> Week { get; init; } = [];

    /// <summary>Open follow-ups that are late or due today, whatever week they fall in. Late ones come first.</summary>
    public IReadOnlyList<FollowUpDto> Attention { get; init; } = [];

    public FollowUpCountsDto Counts { get; init; } = new();
}

/// <summary>POST /crm/leads/{leadId}/follow-ups</summary>
public sealed record ScheduleFollowUpRequest
{
    public string Kind { get; init; } = string.Empty;

    /// <summary>"2026-12-05T16:00" in Indian time, or with an offset.</summary>
    public string DueAt { get; init; } = string.Empty;

    public string? Note { get; init; }
}

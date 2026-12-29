using Pariksha.Domain.Crm;

namespace Pariksha.Application.Abstractions;

public sealed record LeadFilter(string? Search, string? Digits, Guid? CounsellorId, string? Family, string? Source);

public sealed record LeadWrite(
    Guid Id,
    Guid ActorId,
    string ActorName,
    string Name,
    string Phone,
    string? Email,
    string? EmailKey,
    string City,
    string? ParentName,
    string ExamCode,
    int? TargetYear,
    string Level,
    string Source,
    string? ReferredBy,
    string? PreferredBatch,
    Guid CounsellorId,
    decimal CourseFee,
    decimal AdmissionPayment,
    int InstalmentCount,
    bool WhatsappOptIn,
    DateTimeOffset? FollowUpAt);

/// <summary>One part of the payment plan a lead is admitted with.</summary>
public sealed record AdmissionInstalment(int No, decimal Amount, DateOnly DueOn);

public sealed record FollowUpFilter(
    Guid? Id,
    Guid? LeadId,
    bool OpenOnly,
    DateTimeOffset? From,
    DateTimeOffset? To,
    DateTimeOffset? DueBefore,
    Guid? CounsellorId);

public interface ILeadRepository
{
    /// <summary>Every live lead that matches, newest first. Not paged: the board needs them all.</summary>
    Task<IReadOnlyList<LeadRecord>> ListAsync(Guid tenantId, LeadFilter filter, CancellationToken cancellationToken);

    Task<LeadRecord?> GetAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>The full phone number. Every look is written down with the user. Null when the lead is not found.</summary>
    Task<string?> RevealPhoneAsync(Guid tenantId, Guid id, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<LeadEventRecord>> ListEventsAsync(Guid tenantId, Guid leadId, CancellationToken cancellationToken);

    /// <summary>ok, duplicate_phone, unknown_exam or counsellor_not_found. The creation (and the first follow-up) is written on the timeline.</summary>
    Task<LeadCreateRecord> CreateAsync(Guid tenantId, LeadWrite lead, CancellationToken cancellationToken);

    /// <summary>ok, not_found, already_admitted or use_admit (an admission goes through <see cref="AdmitAsync"/>).</summary>
    Task<string> MoveAsync(Guid tenantId, Guid id, Guid actorId, string actorName, string stage, string? lostReason, string? lostNote, CancellationToken cancellationToken);

    /// <summary>ok, not_found or already_admitted.</summary>
    Task<string> UpdateQuoteAsync(Guid tenantId, Guid id, Guid actorId, string actorName, decimal courseFee, decimal scholarshipPercent, decimal admissionPayment, int instalmentCount, decimal payable, CancellationToken cancellationToken);

    /// <summary>Writes a line on the timeline. Null when the lead is not found. Params is a json object.</summary>
    Task<LeadEventRecord?> AddEventAsync(Guid tenantId, Guid leadId, Guid userId, string userName, string code, string paramsJson, string? body, CancellationToken cancellationToken);

    /// <summary>
    /// Turns the lead into a student with a fee plan, in one step. Codes: ok, not_found, already_admitted, no_email, email_taken,
    /// has_plan, schedule_mismatch, batch_not_found, batch_full. Nothing is saved unless it is ok.
    /// </summary>
    Task<LeadAdmitRecord> AdmitAsync(Guid tenantId, Guid leadId, Guid actorId, string actorName, Guid newStudentId, Guid? batchId, IReadOnlyList<AdmissionInstalment> schedule, CancellationToken cancellationToken);

    Task<IReadOnlyList<CounsellorRecord>> ListCounsellorsAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<IReadOnlyList<FollowUpRecord>> ListFollowUpsAsync(Guid tenantId, FollowUpFilter filter, CancellationToken cancellationToken);

    /// <summary>ok, lead_not_found or lead_closed.</summary>
    Task<FollowUpScheduleRecord> ScheduleFollowUpAsync(Guid tenantId, Guid leadId, Guid actorId, string actorName, string kind, DateTimeOffset dueAt, string note, CancellationToken cancellationToken);

    /// <summary>Marks a follow-up done. Doing it twice is fine. False when it is not found.</summary>
    Task<bool> CompleteFollowUpAsync(Guid tenantId, Guid id, Guid actorId, string actorName, CancellationToken cancellationToken);

    /// <summary>The live leads that have one of these phone numbers. The lead import uses it to find repeats.</summary>
    Task<IReadOnlyList<LeadPhoneRecord>> FindByPhonesAsync(Guid tenantId, IReadOnlyCollection<string> phones, CancellationToken cancellationToken);
}

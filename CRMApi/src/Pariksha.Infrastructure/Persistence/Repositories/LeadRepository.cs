using System.Text.Json;
using Pariksha.Application.Abstractions;
using Pariksha.Domain.Crm;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class LeadRepository : ILeadRepository
{
    private readonly IDbExecutor _db;

    public LeadRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<IReadOnlyList<LeadRecord>> ListAsync(Guid tenantId, LeadFilter filter, CancellationToken cancellationToken) =>
        _db.QueryAsync<LeadRecord>(
            DbScope.ForTenant(tenantId),
            "fn_leads_list",
            new
            {
                tenantId,
                search = filter.Search,
                digits = filter.Digits,
                counsellorId = filter.CounsellorId,
                family = filter.Family,
                source = filter.Source,
            },
            cancellationToken);

    public Task<LeadRecord?> GetAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<LeadRecord>(
            DbScope.ForTenant(tenantId),
            "fn_leads_get",
            new { tenantId, id },
            cancellationToken);

    public Task<string?> RevealPhoneAsync(Guid tenantId, Guid id, Guid userId, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string?>(
            DbScope.ForTenant(tenantId),
            "fn_leads_reveal_phone",
            new { tenantId, leadId = id, userId },
            cancellationToken);

    public Task<IReadOnlyList<LeadEventRecord>> ListEventsAsync(Guid tenantId, Guid leadId, CancellationToken cancellationToken) =>
        _db.QueryAsync<LeadEventRecord>(
            DbScope.ForTenant(tenantId),
            "fn_leads_events",
            new { tenantId, leadId },
            cancellationToken);

    public async Task<LeadCreateRecord> CreateAsync(Guid tenantId, LeadWrite lead, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<LeadCreateRecord>(
            DbScope.ForTenant(tenantId),
            "fn_leads_create",
            new
            {
                tenantId,
                id = lead.Id,
                actorId = lead.ActorId,
                actorName = lead.ActorName,
                name = lead.Name,
                phone = lead.Phone,
                email = lead.Email,
                emailKey = lead.EmailKey,
                city = lead.City,
                parentName = lead.ParentName,
                examCode = lead.ExamCode,
                targetYear = lead.TargetYear,
                level = lead.Level,
                source = lead.Source,
                referredBy = lead.ReferredBy,
                preferredBatch = lead.PreferredBatch,
                counsellorId = lead.CounsellorId,
                courseFee = lead.CourseFee,
                admissionPayment = lead.AdmissionPayment,
                instalmentCount = lead.InstalmentCount,
                whatsappOptIn = lead.WhatsappOptIn,
                followUpAt = lead.FollowUpAt,
            },
            cancellationToken) ?? throw new InvalidOperationException("fn_leads_create returned no row.");

    public Task<string> MoveAsync(Guid tenantId, Guid id, Guid actorId, string actorName, string stage, string? lostReason, string? lostNote, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_leads_move",
            new { tenantId, leadId = id, actorId, actorName, stage, lostReason, lostNote },
            cancellationToken);

    public Task<string> UpdateQuoteAsync(Guid tenantId, Guid id, Guid actorId, string actorName, decimal courseFee, decimal scholarshipPercent, decimal admissionPayment, int instalmentCount, decimal payable, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_leads_update_quote",
            new { tenantId, leadId = id, actorId, actorName, courseFee, scholarshipPercent, admissionPayment, instalmentCount, payable },
            cancellationToken);

    public Task<LeadEventRecord?> AddEventAsync(Guid tenantId, Guid leadId, Guid userId, string userName, string code, string paramsJson, string? body, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<LeadEventRecord>(
            DbScope.ForTenant(tenantId),
            "fn_leads_add_event",
            new { tenantId, leadId, userId, userName, code, @params = paramsJson, body },
            cancellationToken);

    public async Task<LeadAdmitRecord> AdmitAsync(Guid tenantId, Guid leadId, Guid actorId, string actorName, Guid newStudentId, Guid? batchId, IReadOnlyList<AdmissionInstalment> schedule, CancellationToken cancellationToken)
    {
        // The routine reads the plan as [{no, amount, due_on}].
        var plan = JsonSerializer.Serialize(schedule.Select(part => new { no = part.No, amount = part.Amount, due_on = part.DueOn.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) }));

        return await _db.QueryFirstOrDefaultAsync<LeadAdmitRecord>(
            DbScope.ForTenant(tenantId),
            "fn_leads_admit",
            new { tenantId, leadId, actorId, actorName, studentId = newStudentId, batchId, schedule = plan },
            cancellationToken) ?? throw new InvalidOperationException("fn_leads_admit returned no row.");
    }

    public Task<IReadOnlyList<CounsellorRecord>> ListCounsellorsAsync(Guid tenantId, CancellationToken cancellationToken) =>
        _db.QueryAsync<CounsellorRecord>(
            DbScope.ForTenant(tenantId),
            "fn_counsellors_list",
            new { tenantId },
            cancellationToken);

    public Task<IReadOnlyList<FollowUpRecord>> ListFollowUpsAsync(Guid tenantId, FollowUpFilter filter, CancellationToken cancellationToken) =>
        _db.QueryAsync<FollowUpRecord>(
            DbScope.ForTenant(tenantId),
            "fn_follow_ups_list",
            new
            {
                tenantId,
                id = filter.Id,
                leadId = filter.LeadId,
                openOnly = filter.OpenOnly,
                @from = filter.From,
                to = filter.To,
                dueBefore = filter.DueBefore,
                counsellorId = filter.CounsellorId,
            },
            cancellationToken);

    public async Task<FollowUpScheduleRecord> ScheduleFollowUpAsync(Guid tenantId, Guid leadId, Guid actorId, string actorName, string kind, DateTimeOffset dueAt, string note, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<FollowUpScheduleRecord>(
            DbScope.ForTenant(tenantId),
            "fn_follow_ups_schedule",
            new { tenantId, leadId, actorId, actorName, kind, dueAt, note },
            cancellationToken) ?? throw new InvalidOperationException("fn_follow_ups_schedule returned no row.");

    public Task<bool> CompleteFollowUpAsync(Guid tenantId, Guid id, Guid actorId, string actorName, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(
            DbScope.ForTenant(tenantId),
            "fn_follow_ups_done",
            new { tenantId, id, actorId, actorName },
            cancellationToken);

    public Task<IReadOnlyList<LeadPhoneRecord>> FindByPhonesAsync(Guid tenantId, IReadOnlyCollection<string> phones, CancellationToken cancellationToken) =>
        _db.QueryAsync<LeadPhoneRecord>(
            DbScope.ForTenant(tenantId),
            "fn_leads_find_by_phones",
            new { tenantId, phones = phones.ToArray() },
            cancellationToken);
}

using System.Text.Json;
using Pariksha.Application.Abstractions;
using Pariksha.Domain.Catalog;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class ExamPlanRepository : IExamPlanRepository
{
    private readonly IDbExecutor _db;

    public ExamPlanRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<IReadOnlyList<ExamFreeTests>> ListExamsAsync(Guid tenantId, CancellationToken cancellationToken) =>
        _db.QueryAsync<ExamFreeTests>(DbScope.ForTenant(tenantId), "fn_exam_plans_exams", new { tenantId }, cancellationToken);

    public Task<IReadOnlyList<ExamPlanRecord>> ListAsync(Guid tenantId, bool onSaleOnly, CancellationToken cancellationToken) =>
        _db.QueryAsync<ExamPlanRecord>(DbScope.ForTenant(tenantId), "fn_exam_plans_list", new { tenantId, onSaleOnly }, cancellationToken);

    public async Task<string> SaveAsync(Guid tenantId, Guid userId, ExamPlanWrite plan, bool isNew, CancellationToken cancellationToken) =>
        await _db.ScalarAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_exam_plans_save",
            new
            {
                tenantId,
                userId,
                id = plan.Id,
                isNew,
                name = plan.Name,
                summary = plan.Summary,
                price = plan.Price,
                isOnSale = plan.OnSale,
                items = JsonSerializer.Serialize(plan.Items, JsonSerializerOptions.Web),
            },
            cancellationToken) ?? PlanSaveCodes.NotFound;

    public Task<bool> SetFreeTestsAsync(Guid tenantId, Guid userId, string examCode, int count, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(DbScope.ForTenant(tenantId), "fn_exam_plans_set_free_tests", new { tenantId, userId, examCode, count }, cancellationToken);

    public Task<StudentPlanGrant?> GiveAsync(Guid tenantId, Guid actorId, Guid studentId, Guid planId, decimal pricePaid, DateTimeOffset now, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<StudentPlanGrant>(
            DbScope.ForTenant(tenantId),
            "fn_student_plans_give",
            new { tenantId, actorId, studentId, planId, pricePaid, now },
            cancellationToken);

    public Task<bool> RevokeAsync(Guid tenantId, Guid actorId, Guid studentPlanId, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(DbScope.ForTenant(tenantId), "fn_student_plans_revoke", new { tenantId, actorId, id = studentPlanId }, cancellationToken);

    public Task<IReadOnlyList<StudentPlanRecord>> ListHoldersAsync(Guid tenantId, Guid planId, CancellationToken cancellationToken) =>
        _db.QueryAsync<StudentPlanRecord>(DbScope.ForTenant(tenantId), "fn_student_plans_list", new { tenantId, planId }, cancellationToken);

    public Task<IReadOnlyList<ExamPlanChangeRecord>> ListChangesAsync(Guid tenantId, int limit, CancellationToken cancellationToken) =>
        _db.QueryAsync<ExamPlanChangeRecord>(DbScope.ForTenant(tenantId), "fn_exam_plan_changes_list", new { tenantId, limit }, cancellationToken);
}

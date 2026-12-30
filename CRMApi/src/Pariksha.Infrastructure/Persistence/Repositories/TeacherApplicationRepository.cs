using Pariksha.Application.Abstractions;
using Pariksha.Domain.Teaching;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class TeacherApplicationRepository : ITeacherApplicationRepository
{
    private readonly IDbExecutor _db;

    public TeacherApplicationRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<string> SubmitAsync(Guid tenantId, Guid userId, NewTeacherApplication application, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_teacher_applications_submit",
            new
            {
                tenantId,
                userId,
                id = application.Id,
                qualification = application.Qualification,
                subjectsText = application.Subjects,
                experience = application.Experience,
                phone = application.Phone,
                fileName = application.FileName,
                contentType = application.ContentType,
                content = application.Content,
            },
            cancellationToken);

    public Task<MyApplicationRecord?> GetMineAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<MyApplicationRecord>(
            DbScope.ForTenant(tenantId), "fn_teacher_applications_mine", new { tenantId, userId }, cancellationToken);

    public Task<IReadOnlyList<ApplicationRecord>> ListAsync(Guid tenantId, string? status, CancellationToken cancellationToken) =>
        _db.QueryAsync<ApplicationRecord>(
            DbScope.ForTenant(tenantId), "fn_teacher_applications_list", new { tenantId, status }, cancellationToken);

    public Task<DocumentRecord?> GetDocumentAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<DocumentRecord>(
            DbScope.ForTenant(tenantId), "fn_teacher_applications_document", new { tenantId, id }, cancellationToken);

    public Task<string> DecideAsync(
        Guid tenantId, Guid actorId, Guid id, bool approve, string? note, IReadOnlyCollection<Guid> subjectIds, DateTimeOffset now, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_teacher_applications_decide",
            new { tenantId, actorId, id, approve, note, subjectIds = subjectIds.ToArray(), now },
            cancellationToken);
}

using Pariksha.Application.Abstractions;
using Pariksha.Domain.Content;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class TeacherSubjectRepository : ITeacherSubjectRepository
{
    private readonly IDbExecutor _db;

    public TeacherSubjectRepository(IDbExecutor db)
    {
        _db = db;
    }

    public async Task<IReadOnlySet<Guid>?> GetAllowedAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken)
    {
        // uuid[] comes back as Guid[], or null when the teacher has no subjects listed.
        var ids = await _db.ScalarAsync<Guid[]?>(
            DbScope.ForTenant(tenantId),
            "fn_teacher_subjects_allowed",
            new { tenantId, userId },
            cancellationToken);

        return ids is null ? null : ids.ToHashSet();
    }

    public Task<IReadOnlyList<TeacherSubjectRecord>> ListAsync(Guid tenantId, Guid teacherId, CancellationToken cancellationToken) =>
        _db.QueryAsync<TeacherSubjectRecord>(
            DbScope.ForTenant(tenantId),
            "fn_teacher_subjects_list",
            new { tenantId, teacherId },
            cancellationToken);

    public Task<IReadOnlyList<TeacherSubjectRecord>> ReplaceAsync(Guid tenantId, Guid teacherId, IReadOnlyCollection<Guid> subjectIds, CancellationToken cancellationToken) =>
        _db.QueryAsync<TeacherSubjectRecord>(
            DbScope.ForTenant(tenantId),
            "fn_teacher_subjects_replace",
            new { tenantId, teacherId, subjectIds = subjectIds.ToArray() },
            cancellationToken);
}

using Pariksha.Domain.Content;

namespace Pariksha.Application.Abstractions;

public interface ITeacherSubjectRepository
{
    /// <summary>The subjects a teacher may edit, or null when the teacher is not limited.</summary>
    Task<IReadOnlySet<Guid>?> GetAllowedAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<TeacherSubjectRecord>> ListAsync(Guid tenantId, Guid teacherId, CancellationToken cancellationToken);

    /// <summary>Replaces the list and returns the subjects that were saved. Ids that are not subjects of the institute are left out.</summary>
    Task<IReadOnlyList<TeacherSubjectRecord>> ReplaceAsync(Guid tenantId, Guid teacherId, IReadOnlyCollection<Guid> subjectIds, CancellationToken cancellationToken);
}

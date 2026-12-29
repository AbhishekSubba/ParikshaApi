using Pariksha.Application.Abstractions;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Services;

public sealed class SubjectAccess : ISubjectAccess
{
    private readonly ICurrentUser _currentUser;
    private readonly ITeacherSubjectRepository _teacherSubjects;

    public SubjectAccess(ICurrentUser currentUser, ITeacherSubjectRepository teacherSubjects)
    {
        _currentUser = currentUser;
        _teacherSubjects = teacherSubjects;
    }

    public Task<IReadOnlySet<Guid>?> GetAllowedAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (_currentUser.Role != Roles.Teacher || _currentUser.UserId is not { } userId)
        {
            return Task.FromResult<IReadOnlySet<Guid>?>(null);
        }

        return _teacherSubjects.GetAllowedAsync(tenantId, userId, cancellationToken);
    }
}

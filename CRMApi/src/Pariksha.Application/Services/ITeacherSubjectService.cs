using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>Limits a teacher to some subjects. A teacher with no subjects listed can use all of them.</summary>
public interface ITeacherSubjectService
{
    Task<Result<TeacherSubjectsDto>> GetAsync(Guid teacherId, CancellationToken cancellationToken);

    /// <summary>Replaces the list. An empty list removes the limit.</summary>
    Task<Result<TeacherSubjectsDto>> SetAsync(Guid teacherId, SetTeacherSubjectsRequest request, CancellationToken cancellationToken);
}

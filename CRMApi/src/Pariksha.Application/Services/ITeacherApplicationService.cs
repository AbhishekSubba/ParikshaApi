using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

public interface ITeacherApplicationService
{
    /// <summary>Hands in an application with the degree. Only a student can, and only one can wait at a time.</summary>
    Task<Result<MyTeacherApplicationDto>> ApplyAsync(ApplyAsTeacherRequest request, string? fileName, byte[] file, CancellationToken cancellationToken);

    /// <summary>The signed-in person's own application. Status "none" when they never applied.</summary>
    Task<Result<MyTeacherApplicationDto>> GetMineAsync(CancellationToken cancellationToken);

    /// <summary>For an Admin or the SuperAdmin.</summary>
    Task<Result<IReadOnlyList<TeacherApplicationDto>>> ListAsync(string? status, CancellationToken cancellationToken);

    /// <summary>The degree. For an Admin or the SuperAdmin, and nobody else, not even the person who handed it in.</summary>
    Task<Result<GeneratedFile>> GetDocumentAsync(Guid id, CancellationToken cancellationToken);

    Task<Result> ApproveAsync(Guid id, ApproveTeacherRequest request, CancellationToken cancellationToken);

    Task<Result> RejectAsync(Guid id, RejectTeacherRequest request, CancellationToken cancellationToken);
}

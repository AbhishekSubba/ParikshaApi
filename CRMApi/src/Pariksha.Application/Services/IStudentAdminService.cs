using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>The students table of the institute admin.</summary>
public interface IStudentAdminService
{
    /// <summary>One page of students, the totals for the whole institute and the cities to filter by.</summary>
    Task<Result<StudentPageDto>> ListAsync(StudentQuery query, CancellationToken cancellationToken);

    /// <summary>Every student that matches the filters as CSV text, not only the page on screen.</summary>
    Task<Result<string>> ExportAsync(StudentQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a student. They can sign in with Google as soon as this succeeds. The batch and the series are given in the same step,
    /// or the student is not added at all.
    /// </summary>
    Task<Result<StudentDto>> AddAsync(AddStudentRequest request, CancellationToken cancellationToken);
}

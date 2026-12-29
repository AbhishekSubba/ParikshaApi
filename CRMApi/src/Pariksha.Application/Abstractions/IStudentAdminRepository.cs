using Pariksha.Domain.Crm;

namespace Pariksha.Application.Abstractions;

public sealed record StudentFilter(
    Guid? BatchId,
    Guid? SeriesId,
    string? City,
    string? Status,
    string? Search,
    string Sort,
    bool Descending,
    int Offset,
    int? Limit);

public sealed record StudentWrite(
    Guid Id,
    string Email,
    string EmailKey,
    string FullName,
    string? Phone,
    string? City,
    Guid? BatchId,
    IReadOnlyList<Guid> SeriesIds);

public interface IStudentAdminRepository
{
    /// <summary>A page of students. The first row's Total is the size of the whole filtered list. A null limit returns everyone.</summary>
    Task<IReadOnlyList<StudentRowRecord>> ListAsync(Guid tenantId, StudentFilter filter, CancellationToken cancellationToken);

    Task<StudentTotalsRecord> GetTotalsAsync(Guid tenantId, CancellationToken cancellationToken);

    /// <summary>The cities students come from, for the filter.</summary>
    Task<IReadOnlyList<string>> ListCitiesAsync(Guid tenantId, CancellationToken cancellationToken);

    /// <summary>ok, duplicate_email, batch_not_found, batch_full or series_not_found. Nothing is saved unless it is ok.</summary>
    Task<string> AddAsync(Guid tenantId, Guid actorId, StudentWrite student, CancellationToken cancellationToken);
}

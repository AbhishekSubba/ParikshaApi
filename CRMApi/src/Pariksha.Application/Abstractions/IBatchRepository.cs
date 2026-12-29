using Pariksha.Domain.Crm;

namespace Pariksha.Application.Abstractions;

/// <summary>Everything the database needs to open a batch.</summary>
public sealed record BatchWrite(
    Guid Id,
    string Name,
    string Family,
    string Schedule,
    string TeacherName,
    int Seats,
    decimal FeePerStudent,
    DateOnly StartsOn,
    IReadOnlyList<Guid> SeriesIds);

public interface IBatchRepository
{
    /// <summary>Every running batch, oldest first, with seats and averages.</summary>
    Task<IReadOnlyList<BatchRecord>> ListAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<BatchRecord?> GetAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>The series each of these batches gives its students.</summary>
    Task<IReadOnlyList<BatchSeriesRecord>> ListSeriesAsync(Guid tenantId, IReadOnlyCollection<Guid> batchIds, CancellationToken cancellationToken);

    /// <summary>The students who joined the batch last, newest first.</summary>
    Task<IReadOnlyList<BatchStudentRecord>> ListRecentStudentsAsync(Guid tenantId, Guid batchId, int limit, CancellationToken cancellationToken);

    /// <summary>ok, duplicate_name or series_not_found.</summary>
    Task<string> CreateAsync(Guid tenantId, Guid actorId, BatchWrite batch, CancellationToken cancellationToken);

    /// <summary>
    /// Puts students into a batch, all or nothing: a student moves from their old batch, and gets the series of the new one.
    /// One row for each student (added, already or not_found), or a single row of batch_not_found or batch_full.
    /// </summary>
    Task<IReadOnlyList<BatchAddRecord>> AddStudentsAsync(Guid tenantId, Guid actorId, Guid batchId, IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken);
}

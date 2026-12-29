using Pariksha.Application.Abstractions;
using Pariksha.Domain.Crm;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class BatchRepository : IBatchRepository
{
    private readonly IDbExecutor _db;

    public BatchRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<IReadOnlyList<BatchRecord>> ListAsync(Guid tenantId, CancellationToken cancellationToken) =>
        _db.QueryAsync<BatchRecord>(
            DbScope.ForTenant(tenantId),
            "fn_batches_list",
            new { tenantId, id = (Guid?)null },
            cancellationToken);

    public Task<BatchRecord?> GetAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<BatchRecord>(
            DbScope.ForTenant(tenantId),
            "fn_batches_list",
            new { tenantId, id = (Guid?)id },
            cancellationToken);

    public Task<IReadOnlyList<BatchSeriesRecord>> ListSeriesAsync(Guid tenantId, IReadOnlyCollection<Guid> batchIds, CancellationToken cancellationToken) =>
        _db.QueryAsync<BatchSeriesRecord>(
            DbScope.ForTenant(tenantId),
            "fn_batches_series",
            new { tenantId, batchIds = batchIds.ToArray() },
            cancellationToken);

    public Task<IReadOnlyList<BatchStudentRecord>> ListRecentStudentsAsync(Guid tenantId, Guid batchId, int limit, CancellationToken cancellationToken) =>
        _db.QueryAsync<BatchStudentRecord>(
            DbScope.ForTenant(tenantId),
            "fn_batches_recent_students",
            new { tenantId, batchId, limit },
            cancellationToken);

    public Task<string> CreateAsync(Guid tenantId, Guid actorId, BatchWrite batch, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_batches_create",
            new
            {
                tenantId,
                id = batch.Id,
                actorId,
                name = batch.Name,
                family = batch.Family,
                schedule = batch.Schedule,
                teacherName = batch.TeacherName,
                seats = batch.Seats,
                feePerStudent = batch.FeePerStudent,
                startsOn = batch.StartsOn,
                seriesIds = batch.SeriesIds.ToArray(),
            },
            cancellationToken);

    public Task<IReadOnlyList<BatchAddRecord>> AddStudentsAsync(Guid tenantId, Guid actorId, Guid batchId, IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken) =>
        _db.QueryAsync<BatchAddRecord>(
            DbScope.ForTenant(tenantId),
            "fn_batches_add_students",
            new { tenantId, actorId, batchId, studentIds = studentIds.ToArray() },
            cancellationToken);
}

using Pariksha.Application.Abstractions;
using Pariksha.Domain.Crm;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class StudentAdminRepository : IStudentAdminRepository
{
    private readonly IDbExecutor _db;

    public StudentAdminRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<IReadOnlyList<StudentRowRecord>> ListAsync(Guid tenantId, StudentFilter filter, CancellationToken cancellationToken) =>
        _db.QueryAsync<StudentRowRecord>(
            DbScope.ForTenant(tenantId),
            "fn_students_list",
            new
            {
                tenantId,
                batchId = filter.BatchId,
                seriesId = filter.SeriesId,
                city = filter.City,
                status = filter.Status,
                search = filter.Search,
                sort = filter.Sort,
                descending = filter.Descending,
                offset = filter.Offset,
                limit = filter.Limit,
            },
            cancellationToken);

    public async Task<StudentTotalsRecord> GetTotalsAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<StudentTotalsRecord>(
            DbScope.ForTenant(tenantId),
            "fn_students_totals",
            new { tenantId },
            cancellationToken) ?? new StudentTotalsRecord();

    public Task<IReadOnlyList<string>> ListCitiesAsync(Guid tenantId, CancellationToken cancellationToken) =>
        _db.QueryAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_students_cities",
            new { tenantId },
            cancellationToken);

    public Task<string> AddAsync(Guid tenantId, Guid actorId, StudentWrite student, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_students_add",
            new
            {
                tenantId,
                actorId,
                id = student.Id,
                email = student.Email,
                emailKey = student.EmailKey,
                fullName = student.FullName,
                phone = student.Phone,
                city = student.City,
                batchId = student.BatchId,
                seriesIds = student.SeriesIds.ToArray(),
            },
            cancellationToken);
}

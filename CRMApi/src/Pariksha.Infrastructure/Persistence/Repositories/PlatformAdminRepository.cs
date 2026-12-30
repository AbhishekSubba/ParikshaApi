using Pariksha.Application.Abstractions;
using Pariksha.Domain.Platform;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class PlatformAdminRepository : IPlatformAdminRepository
{
    private readonly IDbExecutor _db;

    public PlatformAdminRepository(IDbExecutor db)
    {
        _db = db;
    }

    public async Task<PlatformOverviewRecord> GetOverviewAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<PlatformOverviewRecord>(
            DbScope.ForTenant(tenantId), "fn_platform_overview", new { tenantId, now }, cancellationToken)
        ?? new PlatformOverviewRecord();

    public Task<IReadOnlyList<PlatformItemRecord>> ListAsync(
        Guid tenantId, string kind, string? search, bool deleted, int offset, int limit, CancellationToken cancellationToken) =>
        _db.QueryAsync<PlatformItemRecord>(
            DbScope.ForTenant(tenantId), "fn_platform_items", new { tenantId, kind, search, deleted, offset, limit }, cancellationToken);

    public Task<string> DeleteAsync(Guid tenantId, string kind, Guid id, DateTimeOffset now, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(DbScope.ForTenant(tenantId), "fn_platform_delete", new { tenantId, kind, id, now }, cancellationToken);

    public Task<string> RestoreAsync(Guid tenantId, string kind, Guid id, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(DbScope.ForTenant(tenantId), "fn_platform_restore", new { tenantId, kind, id }, cancellationToken);
}

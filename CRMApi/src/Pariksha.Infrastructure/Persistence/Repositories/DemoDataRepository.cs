using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class DemoDataRepository : IDemoDataRepository
{
    private readonly IDbExecutor _db;

    public DemoDataRepository(IDbExecutor db)
    {
        _db = db;
    }

    public async Task<DemoSeedRecord> SeedAsync(Guid tenantId, Guid adminId, DateOnly today, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<DemoSeedRecord>(
            DbScope.ForTenant(tenantId),
            "fn_seed_demo_data",
            new { tenantId, adminId, today },
            cancellationToken) ?? throw new InvalidOperationException("fn_seed_demo_data returned no row.");
}

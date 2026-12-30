using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class GuestRepository : IGuestRepository
{
    private readonly IDbExecutor _db;

    public GuestRepository(IDbExecutor db)
    {
        _db = db;
    }

    public async Task<GuestRecord> OpenAsync(
        Guid tenantId, byte[]? keyHash, Guid newId, byte[] newKeyHash, string? ipAddress, DateTimeOffset now, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<GuestRecord>(
            DbScope.ForTenant(tenantId),
            "fn_guests_open",
            new { tenantId, keyHash, newId, newKeyHash, ip = ipAddress, now },
            cancellationToken)
        ?? throw new InvalidOperationException("fn_guests_open returned no row.");
}

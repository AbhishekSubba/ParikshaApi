using Pariksha.Application.Abstractions;
using Pariksha.Domain.Auditing;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class AuditRepository : IAuditRepository
{
    private readonly IDbExecutor _db;

    public AuditRepository(IDbExecutor db)
    {
        _db = db;
    }

    public async Task RecordAsync(AuditEntry entry, CancellationToken cancellationToken) =>
        await _db.ScalarAsync<Guid>(
            Scope(entry.TenantId),
            "fn_audit_record",
            new
            {
                tenantId = entry.TenantId,
                actorId = entry.ActorId,
                actorRole = entry.ActorRole,
                action = entry.Action,
                entityType = entry.EntityType,
                entityId = entry.EntityId,
                method = entry.Method,
                path = entry.Path,
                statusCode = entry.StatusCode,
                ip = entry.Ip,
                userAgent = entry.UserAgent,
            },
            cancellationToken);

    public Task<IReadOnlyList<AuditRecord>> ListAsync(Guid? tenantId, AuditFilter filter, CancellationToken cancellationToken) =>
        _db.QueryAsync<AuditRecord>(
            Scope(tenantId),
            "fn_audit_list",
            new
            {
                tenantId,
                actorId = filter.ActorId,
                action = filter.Action,
                entityType = filter.EntityType,
                entityId = filter.EntityId,
                @from = filter.From,
                to = filter.To,
                offset = filter.Offset,
                limit = filter.Limit,
            },
            cancellationToken);

    public Task<int> CleanupAsync(DateTimeOffset before, int limit, CancellationToken cancellationToken) =>
        _db.ScalarAsync<int>(
            DbScope.Platform,
            "fn_audit_cleanup",
            new { before, limit },
            cancellationToken);

    /// <summary>An institute's rows are written and read as that institute. The platform owner's rows have no institute.</summary>
    private static DbScope Scope(Guid? tenantId) => tenantId is { } id ? DbScope.ForTenant(id) : DbScope.Platform;
}

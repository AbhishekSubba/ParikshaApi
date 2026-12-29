using Pariksha.Domain.Auditing;

namespace Pariksha.Application.Abstractions;

/// <summary>One thing to write into the audit log. TenantId is null for the platform owner's own work.</summary>
public sealed record AuditEntry(
    Guid? TenantId,
    Guid? ActorId,
    string ActorRole,
    string Action,
    string? EntityType,
    Guid? EntityId,
    string Method,
    string Path,
    int StatusCode,
    string? Ip,
    string? UserAgent);

/// <summary>What to find in the log. A null From or To leaves that side open; To is not included.</summary>
public sealed record AuditFilter(
    Guid? ActorId,
    string? Action,
    string? EntityType,
    Guid? EntityId,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int Offset,
    int? Limit);

public interface IAuditRepository
{
    Task RecordAsync(AuditEntry entry, CancellationToken cancellationToken);

    /// <summary>One institute's rows, or the platform owner's own rows (the ones without an institute) when tenantId is null.</summary>
    Task<IReadOnlyList<AuditRecord>> ListAsync(Guid? tenantId, AuditFilter filter, CancellationToken cancellationToken);

    /// <summary>Deletes up to limit rows older than the cutoff, in every institute. Returns how many went.</summary>
    Task<int> CleanupAsync(DateTimeOffset before, int limit, CancellationToken cancellationToken);
}

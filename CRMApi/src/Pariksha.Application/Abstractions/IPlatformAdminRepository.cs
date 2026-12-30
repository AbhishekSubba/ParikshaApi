using Pariksha.Domain.Platform;

namespace Pariksha.Application.Abstractions;

public interface IPlatformAdminRepository
{
    Task<PlatformOverviewRecord> GetOverviewAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<PlatformItemRecord>> ListAsync(Guid tenantId, string kind, string? search, bool deleted, int offset, int limit, CancellationToken cancellationToken);

    /// <summary>ok, not_found, protected or unknown_kind.</summary>
    Task<string> DeleteAsync(Guid tenantId, string kind, Guid id, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>ok, not_found, conflict or unknown_kind.</summary>
    Task<string> RestoreAsync(Guid tenantId, string kind, Guid id, CancellationToken cancellationToken);
}

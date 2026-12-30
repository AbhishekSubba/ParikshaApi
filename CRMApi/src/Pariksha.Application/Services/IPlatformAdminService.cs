using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>What only the SuperAdmin may do.</summary>
public interface IPlatformAdminService
{
    Task<Result<PlatformOverviewDto>> GetOverviewAsync(CancellationToken cancellationToken);

    /// <summary>One page of people, tests, series, questions, batches, leads or coupons.</summary>
    Task<Result<PagedResult<PlatformItemDto>>> ListAsync(string kind, PlatformItemsQuery query, CancellationToken cancellationToken);

    /// <summary>Takes something away without erasing it. Fails with ITEM_NOT_FOUND or ITEM_PROTECTED.</summary>
    Task<Result> DeleteAsync(string kind, Guid id, CancellationToken cancellationToken);

    /// <summary>Brings something back. Fails with ITEM_NOT_FOUND or RESTORE_CONFLICT.</summary>
    Task<Result> RestoreAsync(string kind, Guid id, CancellationToken cancellationToken);
}

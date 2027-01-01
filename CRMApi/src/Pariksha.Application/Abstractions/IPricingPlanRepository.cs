using Pariksha.Domain.Catalog;

namespace Pariksha.Application.Abstractions;

public interface IPricingPlanRepository
{
    Task<IReadOnlyList<PricingPlanRecord>> ListAsync(Guid tenantId, bool visibleOnly, CancellationToken cancellationToken);

    /// <summary>False when there is no such card. The Action of the record is not saved.</summary>
    Task<bool> UpdateAsync(Guid tenantId, Guid userId, PricingPlanRecord plan, CancellationToken cancellationToken);
}

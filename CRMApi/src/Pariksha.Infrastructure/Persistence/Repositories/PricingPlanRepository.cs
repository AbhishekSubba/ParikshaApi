using Pariksha.Application.Abstractions;
using Pariksha.Domain.Catalog;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class PricingPlanRepository : IPricingPlanRepository
{
    private readonly IDbExecutor _db;

    public PricingPlanRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<IReadOnlyList<PricingPlanRecord>> ListAsync(Guid tenantId, bool visibleOnly, CancellationToken cancellationToken) =>
        _db.QueryAsync<PricingPlanRecord>(
            DbScope.ForTenant(tenantId),
            "fn_pricing_plans_list",
            new { tenantId, visibleOnly },
            cancellationToken);

    public Task<bool> CreateAsync(Guid tenantId, Guid userId, PricingPlanRecord plan, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(
            DbScope.ForTenant(tenantId),
            "fn_pricing_plans_create",
            new
            {
                tenantId,
                userId,
                id = plan.Id,
                name = plan.Name,
                tag = plan.Tag,
                summary = plan.Summary,
                price = plan.Price,
                priceNote = plan.PriceNote,
                features = plan.Features,
                hiddenFeatures = plan.HiddenFeatures,
                highlighted = plan.Highlighted,
                cta = plan.Cta,
                action = plan.Action,
                isVisible = plan.IsVisible,
                hiddenParts = plan.HiddenParts,
                maxCards = PlanLimits.MaxCards,
            },
            cancellationToken);

    public Task<bool> UpdateAsync(Guid tenantId, Guid userId, PricingPlanRecord plan, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(
            DbScope.ForTenant(tenantId),
            "fn_pricing_plans_update",
            new
            {
                tenantId,
                userId,
                id = plan.Id,
                name = plan.Name,
                tag = plan.Tag,
                summary = plan.Summary,
                price = plan.Price,
                priceNote = plan.PriceNote,
                features = plan.Features,
                hiddenFeatures = plan.HiddenFeatures,
                highlighted = plan.Highlighted,
                cta = plan.Cta,
                isVisible = plan.IsVisible,
                hiddenParts = plan.HiddenParts,
            },
            cancellationToken);
}

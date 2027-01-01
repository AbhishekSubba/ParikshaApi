using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Catalog;

namespace Pariksha.Application.Services;

public interface IPricingPlanService
{
    /// <summary>The cards visitors see, without the parts an Admin hid.</summary>
    Task<Result<IReadOnlyList<PricingPlanDto>>> ListPublicAsync(CancellationToken cancellationToken);

    /// <summary>Every card in full, for the Admin.</summary>
    Task<Result<IReadOnlyList<AdminPricingPlanDto>>> ListAdminAsync(CancellationToken cancellationToken);

    Task<Result<AdminPricingPlanDto>> UpdateAsync(string id, UpdatePricingPlanRequest request, CancellationToken cancellationToken);
}

public sealed class PricingPlanService : IPricingPlanService
{
    private readonly IPricingPlanRepository _plans;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantContext _tenantContext;
    private readonly IValidator<UpdatePricingPlanRequest> _validator;

    public PricingPlanService(
        IPricingPlanRepository plans,
        ICurrentUser currentUser,
        ITenantContext tenantContext,
        IValidator<UpdatePricingPlanRequest> validator)
    {
        _plans = plans;
        _currentUser = currentUser;
        _tenantContext = tenantContext;
        _validator = validator;
    }

    public async Task<Result<IReadOnlyList<PricingPlanDto>>> ListPublicAsync(CancellationToken cancellationToken)
    {
        if (_tenantContext.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var plans = await _plans.ListAsync(tenantId, visibleOnly: true, cancellationToken);
        return Result<IReadOnlyList<PricingPlanDto>>.Success(plans.Select(ToPublicDto).ToList());
    }

    public async Task<Result<IReadOnlyList<AdminPricingPlanDto>>> ListAdminAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var plans = await _plans.ListAsync(tenantId, visibleOnly: false, cancellationToken);
        return Result<IReadOnlyList<AdminPricingPlanDto>>.Success(plans.Select(ToAdminDto).ToList());
    }

    public async Task<Result<AdminPricingPlanDto>> UpdateAsync(string id, UpdatePricingPlanRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = Clean(request);
        var result = await _validator.ValidateAsync(request, cancellationToken);
        if (!result.IsValid)
        {
            return Errors.Validation(result.Errors
                .GroupBy(failure => char.ToLowerInvariant(failure.PropertyName[0]) + failure.PropertyName[1..])
                .ToDictionary(group => group.Key, group => group.Select(failure => failure.ErrorMessage).Distinct().ToArray()));
        }

        var plan = new PricingPlanRecord
        {
            Id = id,
            Name = request.Name,
            Tag = request.Tag,
            Summary = request.Summary,
            Price = request.Price,
            PriceNote = request.PriceNote,
            Features = request.Features.Select(feature => feature.Text).ToArray(),
            HiddenFeatures = request.Features.Where(feature => !feature.Shown).Select(feature => feature.Text).ToArray(),
            Highlighted = request.Highlighted,
            Cta = request.Cta,
            IsVisible = request.Visible,
            HiddenParts = request.HiddenParts.ToArray(),
        };

        return await _plans.UpdateAsync(tenantId, userId, plan, cancellationToken) ? ToAdminDto(plan) : Errors.PricingPlanNotFound;
    }

    /// <summary>Trims every text. JSON can carry null where the type says it cannot.</summary>
    private static UpdatePricingPlanRequest Clean(UpdatePricingPlanRequest? request)
    {
        request ??= new UpdatePricingPlanRequest();
        return request with
        {
            Name = Trim(request.Name),
            Tag = Trim(request.Tag),
            Summary = Trim(request.Summary),
            PriceNote = Trim(request.PriceNote),
            Cta = Trim(request.Cta),
            Features = (request.Features ?? []).Select(feature => new PlanFeatureDto { Text = Trim(feature?.Text), Shown = feature?.Shown ?? false }).ToList(),
            HiddenParts = (request.HiddenParts ?? []).Distinct(StringComparer.Ordinal).ToList(),
        };
    }

    private static string Trim(string? text) => (text ?? string.Empty).Trim();

    private static PricingPlanDto ToPublicDto(PricingPlanRecord plan)
    {
        bool Shows(string part) => !plan.HiddenParts.Contains(part);
        return new PricingPlanDto
        {
            Id = plan.Id,
            Name = plan.Name,
            Tag = Shows(PlanParts.Tag) ? plan.Tag : null,
            Summary = Shows(PlanParts.Summary) ? plan.Summary : null,
            Price = Shows(PlanParts.Price) ? plan.Price : null,
            PriceNote = Shows(PlanParts.Price) ? plan.PriceNote : null,
            Features = plan.Features.Except(plan.HiddenFeatures, StringComparer.Ordinal).ToList(),
            Highlighted = plan.Highlighted,
            Cta = Shows(PlanParts.Button) ? plan.Cta : null,
            Action = plan.Action,
        };
    }

    private static AdminPricingPlanDto ToAdminDto(PricingPlanRecord plan) => new()
    {
        Id = plan.Id,
        Name = plan.Name,
        Tag = plan.Tag,
        Summary = plan.Summary,
        Price = plan.Price,
        PriceNote = plan.PriceNote,
        Features = plan.Features.Select(text => new PlanFeatureDto { Text = text, Shown = !plan.HiddenFeatures.Contains(text) }).ToList(),
        Highlighted = plan.Highlighted,
        Cta = plan.Cta,
        Visible = plan.IsVisible,
        HiddenParts = plan.HiddenParts,
    };
}

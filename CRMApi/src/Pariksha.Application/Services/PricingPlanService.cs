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

    /// <summary>Adds a card at the end of the page.</summary>
    Task<Result<AdminPricingPlanDto>> CreateAsync(CreatePricingPlanRequest request, CancellationToken cancellationToken);

    Task<Result<AdminPricingPlanDto>> UpdateAsync(string id, UpdatePricingPlanRequest request, CancellationToken cancellationToken);
}

public sealed class PricingPlanService : IPricingPlanService
{
    private readonly IPricingPlanRepository _plans;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantContext _tenantContext;
    private readonly IValidator<CreatePricingPlanRequest> _createValidator;
    private readonly IValidator<UpdatePricingPlanRequest> _updateValidator;

    public PricingPlanService(
        IPricingPlanRepository plans,
        ICurrentUser currentUser,
        ITenantContext tenantContext,
        IValidator<CreatePricingPlanRequest> createValidator,
        IValidator<UpdatePricingPlanRequest> updateValidator)
    {
        _plans = plans;
        _currentUser = currentUser;
        _tenantContext = tenantContext;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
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

    public async Task<Result<AdminPricingPlanDto>> CreateAsync(CreatePricingPlanRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = Clean(request);
        if (await ProblemsAsync(_createValidator, request, cancellationToken) is { } problems)
        {
            return problems;
        }

        var plan = ToRecord($"plan-{Guid.CreateVersion7():N}", request, request.Action);
        return await _plans.CreateAsync(tenantId, userId, plan, cancellationToken) ? ToAdminDto(plan) : Errors.PricingPlansFull;
    }

    public async Task<Result<AdminPricingPlanDto>> UpdateAsync(string id, UpdatePricingPlanRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = Clean(request);
        if (await ProblemsAsync(_updateValidator, request, cancellationToken) is { } problems)
        {
            return problems;
        }

        // The action is not saved, so read the card back for it.
        if (!await _plans.UpdateAsync(tenantId, userId, ToRecord(id, request, string.Empty), cancellationToken))
        {
            return Errors.PricingPlanNotFound;
        }

        var saved = (await _plans.ListAsync(tenantId, visibleOnly: false, cancellationToken)).FirstOrDefault(plan => plan.Id == id);
        return saved is null ? Errors.PricingPlanNotFound : ToAdminDto(saved);
    }

    private static async Task<Error?> ProblemsAsync<T>(IValidator<T> validator, T request, CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);
        return result.IsValid
            ? null
            : Errors.Validation(result.Errors
                .GroupBy(failure => char.ToLowerInvariant(failure.PropertyName[0]) + failure.PropertyName[1..])
                .ToDictionary(group => group.Key, group => group.Select(failure => failure.ErrorMessage).Distinct().ToArray()));
    }

    private static PricingPlanRecord ToRecord(string id, UpdatePricingPlanRequest request, string action) => new()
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
        Action = action,
        IsVisible = request.Visible,
        HiddenParts = request.HiddenParts.ToArray(),
    };

    /// <summary>Trims every text. JSON can carry null where the type says it cannot.</summary>
    private static T Clean<T>(T? request)
        where T : UpdatePricingPlanRequest, new()
    {
        request ??= new T();
        return (T)(request with
        {
            Name = Trim(request.Name),
            Tag = Trim(request.Tag),
            Summary = Trim(request.Summary),
            PriceNote = Trim(request.PriceNote),
            Cta = Trim(request.Cta),
            Features = (request.Features ?? []).Select(feature => new PlanFeatureDto { Text = Trim(feature?.Text), Shown = feature?.Shown ?? false }).ToList(),
            HiddenParts = (request.HiddenParts ?? []).Distinct(StringComparer.Ordinal).ToList(),
        });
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
        Action = plan.Action,
        Visible = plan.IsVisible,
        HiddenParts = plan.HiddenParts,
    };
}

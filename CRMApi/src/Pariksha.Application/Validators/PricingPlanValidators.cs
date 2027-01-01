using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Catalog;

namespace Pariksha.Application.Validators;

/// <summary>The service has already trimmed the texts. A part may be empty only while it is hidden.</summary>
public sealed class UpdatePricingPlanRequestValidator : AbstractValidator<UpdatePricingPlanRequest>
{
    public UpdatePricingPlanRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Enter a name for the card.")
            .MaximumLength(PlanLimits.MaxNameLength).WithMessage($"Use at most {PlanLimits.MaxNameLength} characters.");

        RuleFor(request => request.Tag)
            .Must((request, tag) => tag.Length > 0 || request.HiddenParts.Contains(PlanParts.Tag)).WithMessage("Enter a label, or hide it.")
            .MaximumLength(PlanLimits.MaxTagLength).WithMessage($"Use at most {PlanLimits.MaxTagLength} characters.");

        RuleFor(request => request.Summary)
            .Must((request, summary) => summary.Length > 0 || request.HiddenParts.Contains(PlanParts.Summary)).WithMessage("Enter a summary, or hide it.")
            .MaximumLength(PlanLimits.MaxSummaryLength).WithMessage($"Use at most {PlanLimits.MaxSummaryLength} characters.");

        RuleFor(request => request.Price).IsSellingPrice();

        RuleFor(request => request.PriceNote)
            .MaximumLength(PlanLimits.MaxPriceNoteLength).WithMessage($"Use at most {PlanLimits.MaxPriceNoteLength} characters.");

        RuleFor(request => request.Cta)
            .Must((request, cta) => cta.Length > 0 || request.HiddenParts.Contains(PlanParts.Button)).WithMessage("Enter the text of the button, or hide it.")
            .MaximumLength(PlanLimits.MaxCtaLength).WithMessage($"Use at most {PlanLimits.MaxCtaLength} characters.");

        RuleFor(request => request.Features)
            .Must(features => features.Count <= PlanLimits.MaxFeatures).WithMessage($"Use at most {PlanLimits.MaxFeatures} lines.")
            .Must(features => features.All(feature => feature.Text.Length is > 0 and <= PlanLimits.MaxFeatureLength))
            .WithMessage($"Every line needs 1 to {PlanLimits.MaxFeatureLength} characters.")
            .Must(features => features.Select(feature => feature.Text).Distinct(StringComparer.Ordinal).Count() == features.Count)
            .WithMessage("Two lines are the same. Change or remove one.");

        RuleFor(request => request.HiddenParts)
            .Must(parts => parts.All(PlanParts.IsValid)).WithMessage("Only the label, the summary, the price and the button can be hidden.");
    }
}

public sealed class CreatePricingPlanRequestValidator : AbstractValidator<CreatePricingPlanRequest>
{
    public CreatePricingPlanRequestValidator()
    {
        Include(new UpdatePricingPlanRequestValidator());
        RuleFor(request => request.Action)
            .Must(PlanActions.IsValid).WithMessage("Choose where the button leads.");
    }
}

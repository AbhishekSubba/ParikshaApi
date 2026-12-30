using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Catalog;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Validators;

internal static class SeriesCheck
{
    public static bool HasAtMostTwoDecimals(decimal value) => decimal.Round(value, 2) == value;

    public static IRuleBuilderOptions<T, decimal> IsSellingPrice<T>(this IRuleBuilder<T, decimal> rule) => rule
        .GreaterThanOrEqualTo(SeriesLimits.MinPrice).WithMessage("Enter a selling price of at least ₹1.")
        .LessThanOrEqualTo(SeriesLimits.MaxPrice).WithMessage("Enter a smaller selling price.")
        .Must(HasAtMostTwoDecimals).WithMessage("Use at most two decimals.");

    public static IRuleBuilderOptions<T, decimal> IsMrpFor<T>(this IRuleBuilder<T, decimal> rule, Func<T, decimal> price) => rule
        .Must((request, mrp) => mrp >= price(request)).WithMessage("The MRP cannot be lower than the selling price.")
        .LessThanOrEqualTo(SeriesLimits.MaxPrice * 2).WithMessage("Enter a smaller MRP.")
        .Must(HasAtMostTwoDecimals).WithMessage("Use at most two decimals.");

    public static IRuleBuilderOptions<T, int> IsValidityMonths<T>(this IRuleBuilder<T, int> rule) => rule
        .InclusiveBetween(SeriesLimits.MinValidityMonths, SeriesLimits.MaxValidityMonths)
        .WithMessage($"Choose between {SeriesLimits.MinValidityMonths} and {SeriesLimits.MaxValidityMonths} months.");
}

public sealed class CreateSeriesRequestValidator : AbstractValidator<CreateSeriesRequest>
{
    public CreateSeriesRequestValidator()
    {
        RuleFor(request => request.Name)
            .Must(name => (name ?? string.Empty).Trim().Length >= SeriesLimits.MinNameLength)
            .WithMessage($"Use at least {SeriesLimits.MinNameLength} characters.")
            .Must(name => (name ?? string.Empty).Trim().Length <= SeriesLimits.MaxNameLength)
            .WithMessage($"Use at most {SeriesLimits.MaxNameLength} characters.");

        RuleFor(request => request.Exam)
            .Must(ExamPatterns.IsKnown).WithMessage("Choose an exam: JEE Main, JEE Advanced, NEET UG, UPSC Prelims, SSC CGL or Bank PO.");

        RuleFor(request => request.Kind)
            .Must(SeriesKinds.IsValid).WithMessage("Choose a test series or previous-year papers.")
            .When(request => request.Kind is not null);

        // Previous-year papers are free, so only a test series needs a price.
        When(request => request.Kind != SeriesKinds.PreviousYear, () =>
        {
            RuleFor(request => request.Price).IsSellingPrice();
            RuleFor(request => request.Mrp).IsMrpFor<CreateSeriesRequest>(request => request.Price);
            RuleFor(request => request.ValidityMonths).IsValidityMonths();
        });
    }
}

public sealed class UpdateSeriesRequestValidator : AbstractValidator<UpdateSeriesRequest>
{
    public UpdateSeriesRequestValidator()
    {
        RuleFor(request => request.Name)
            .Must(name => (name ?? string.Empty).Trim().Length >= SeriesLimits.MinNameLength)
            .WithMessage($"Use at least {SeriesLimits.MinNameLength} characters.")
            .Must(name => (name ?? string.Empty).Trim().Length <= SeriesLimits.MaxNameLength)
            .WithMessage($"Use at most {SeriesLimits.MaxNameLength} characters.");

        RuleFor(request => request.Tagline)
            .Must(tagline => (tagline ?? string.Empty).Trim().Length > 0)
            .WithMessage("Write one line that tells students what they get.")
            .Must(tagline => (tagline ?? string.Empty).Trim().Length <= SeriesLimits.MaxTaglineLength)
            .WithMessage($"Use at most {SeriesLimits.MaxTaglineLength} characters.");

        RuleFor(request => request.Status)
            .Must(SeriesStatuses.IsEditable).WithMessage("Choose draft or published.");
    }
}

public sealed class UpdatePricingRequestValidator : AbstractValidator<UpdatePricingRequest>
{
    public UpdatePricingRequestValidator()
    {
        RuleFor(request => request.Price).IsSellingPrice();
        RuleFor(request => request.Mrp).IsMrpFor<UpdatePricingRequest>(request => request.Price);
        RuleFor(request => request.ValidityMonths).IsValidityMonths();
        RuleFor(request => request.FreeTestCount)
            .GreaterThanOrEqualTo(0).WithMessage("Choose 0 or more free tests.");
    }
}

public sealed class CreateCouponRequestValidator : AbstractValidator<CreateCouponRequest>
{
    /// <summary>The code has already been through <c>Pricing.NormalizeCode</c>.</summary>
    public CreateCouponRequestValidator()
    {
        RuleFor(request => request.Code)
            .Must(Pricing.IsValidCode)
            .WithMessage($"Use {SeriesLimits.MinCouponCodeLength} to {SeriesLimits.MaxCouponCodeLength} letters and numbers, with no spaces.");

        RuleFor(request => request.Kind)
            .Must(CouponKinds.IsValid).WithMessage("Choose percent or amount.");

        RuleFor(request => request.Value)
            .InclusiveBetween(1, SeriesLimits.MaxPercentOff)
            .WithMessage($"Choose a discount between 1% and {SeriesLimits.MaxPercentOff}%.")
            .When(request => request.Kind == CouponKinds.Percent);

        RuleFor(request => request.Value)
            .GreaterThanOrEqualTo(1).WithMessage("Choose an amount of at least ₹1.")
            .Must(SeriesCheck.HasAtMostTwoDecimals).WithMessage("Use at most two decimals.")
            .When(request => request.Kind == CouponKinds.Amount);

        RuleFor(request => request.MaxUses)
            .GreaterThanOrEqualTo(1).WithMessage("Choose 1 or more uses.")
            .When(request => request.MaxUses.HasValue);
    }
}

public sealed class GrantSeriesRequestValidator : AbstractValidator<GrantSeriesRequest>
{
    public GrantSeriesRequestValidator()
    {
        RuleFor(request => request.Emails)
            .Must(emails => emails.Count > 0).WithMessage("Enter at least one email.")
            .Must(emails => emails.Count <= SeriesLimits.MaxGrantEmails).WithMessage($"Enter at most {SeriesLimits.MaxGrantEmails} emails at a time.")
            .Must(emails => emails.All(email => EmailNormalizer.TryNormalize(email, out _, out _))).WithMessage("Every email must be a valid email.");
    }
}

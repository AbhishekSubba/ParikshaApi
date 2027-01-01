using FluentValidation;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Catalog;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Validators;

/// <summary>The service has already trimmed the texts.</summary>
public sealed class SaveExamPlanRequestValidator : AbstractValidator<SaveExamPlanRequest>
{
    public SaveExamPlanRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Enter a name for the plan.")
            .MaximumLength(ExamPlanRules.MaxNameLength).WithMessage($"Use at most {ExamPlanRules.MaxNameLength} characters.");

        RuleFor(request => request.Summary)
            .MaximumLength(ExamPlanRules.MaxSummaryLength).WithMessage($"Use at most {ExamPlanRules.MaxSummaryLength} characters.");

        RuleFor(request => request.Price).IsSellingPrice();

        RuleFor(request => request.Items)
            .Cascade(CascadeMode.Stop)
            .Must(items => items.Count is > 0 and <= ExamPlanRules.MaxItems).WithMessage($"Choose 1 to {ExamPlanRules.MaxItems} exams or series.")
            .Must(items => items.All(item => item is not null && (item.ExamCode is null) != (item.SeriesId is null)))
            .WithMessage("Each line is one exam or one series.")
            .Must(items => items.All(item => item.ExamCode is null || ExamPatterns.IsKnown(item.ExamCode))).WithMessage("Choose an exam from the list.")
            .Must(items => items.Select(item => item.ExamCode ?? item.SeriesId.ToString()).Distinct().Count() == items.Count)
            .WithMessage("The same exam or series is there twice.")
            .Must(items => items.All(item => item.FreeTests is null or (>= 0 and <= ExamPlanRules.MaxFreeTests)))
            .WithMessage($"Free tests go from 0 to {ExamPlanRules.MaxFreeTests}.");
    }
}

public sealed class SetFreeTestsRequestValidator : AbstractValidator<SetFreeTestsRequest>
{
    public SetFreeTestsRequestValidator()
    {
        RuleFor(request => request.FreeTestCount)
            .InclusiveBetween(0, ExamPlanRules.MaxFreeTests).WithMessage($"Choose between 0 and {ExamPlanRules.MaxFreeTests} free tests.");
    }
}

public sealed class GivePlanRequestValidator : AbstractValidator<GivePlanRequest>
{
    public GivePlanRequestValidator()
    {
        RuleFor(request => request.Emails)
            .Cascade(CascadeMode.Stop)
            .Must(emails => emails.Count > 0).WithMessage("Enter at least one email.")
            .Must(emails => emails.Count <= SeriesLimits.MaxGrantEmails).WithMessage($"Enter at most {SeriesLimits.MaxGrantEmails} emails at a time.")
            .Must(emails => emails.All(email => EmailNormalizer.TryNormalize(email, out _, out _))).WithMessage("Every email must be a valid email.");

        RuleFor(request => request.PricePaid)
            .InclusiveBetween(0, SeriesLimits.MaxPrice).WithMessage("Enter the amount paid, or 0.")
            .Must(price => decimal.Round(price, 2) == price).WithMessage("Use at most two decimals.");
    }
}

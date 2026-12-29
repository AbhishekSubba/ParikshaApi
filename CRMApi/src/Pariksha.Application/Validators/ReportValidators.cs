using FluentValidation;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Validators;

public sealed class ReportQueryValidator : AbstractValidator<ReportQuery>
{
    private static readonly DateOnly MinDay = new(2000, 1, 1);
    private static readonly DateOnly MaxDay = new(2100, 1, 1);

    public ReportQueryValidator()
    {
        RuleFor(query => query.From)
            .Must(day => day is null || (day >= MinDay && day <= MaxDay)).WithMessage("Choose a day between 2000 and 2100.");

        RuleFor(query => query.To)
            .Must(day => day is null || (day >= MinDay && day <= MaxDay)).WithMessage("Choose a day between 2000 and 2100.")
            .Must((query, to) => to is null || query.From is null || query.From <= to)
            .WithMessage("The last day cannot be before the first day.");

        RuleFor(query => query.Status)
            .Must(status => status is null || status.Length <= 30).WithMessage("Use at most 30 characters.");

        RuleFor(query => query.Search)
            .Must(search => search is null || search.Length <= 100).WithMessage("Use at most 100 characters.");
    }
}

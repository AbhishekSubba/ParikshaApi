using FluentValidation;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Validators;

public sealed class AuditQueryValidator : AbstractValidator<AuditQuery>
{
    private static readonly DateOnly MinDay = new(2000, 1, 1);
    private static readonly DateOnly MaxDay = new(2100, 1, 1);

    public AuditQueryValidator()
    {
        RuleFor(query => query.Action)
            .Must(action => action is null || action.Length <= 120).WithMessage("Use at most 120 characters.");

        RuleFor(query => query.EntityType)
            .Must(type => type is null || type.Length <= 80).WithMessage("Use at most 80 characters.");

        RuleFor(query => query.From)
            .Must(day => day is null || (day >= MinDay && day <= MaxDay)).WithMessage("Choose a day between 2000 and 2100.");

        RuleFor(query => query.To)
            .Must(day => day is null || (day >= MinDay && day <= MaxDay)).WithMessage("Choose a day between 2000 and 2100.")
            .Must((query, to) => to is null || query.From is null || query.From <= to)
            .WithMessage("The last day cannot be before the first day.");
    }
}

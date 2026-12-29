using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Validators;

public sealed class InviteStaffRequestValidator : AbstractValidator<InviteStaffRequest>
{
    public InviteStaffRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Enter the person's name.")
            .MaximumLength(120).WithMessage("The name is too long.");

        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Enter the Google account email.")
            .MaximumLength(254).WithMessage("The email is too long.")
            .Must(email => EmailNormalizer.TryNormalize(email, out _, out _)).WithMessage("Enter a valid email.");

        RuleFor(request => request.Role)
            .Must(role => ClientRoles.TryToStaffRole(role, out _)).WithMessage("Choose a role: admin, teacher, counsellor or accounts.");

        RuleFor(request => request.Area)
            .NotNull().WithMessage("Enter what this person looks after.")
            .MaximumLength(120).WithMessage("The area is too long.");
    }
}

public sealed class UpdateStaffRequestValidator : AbstractValidator<UpdateStaffRequest>
{
    public UpdateStaffRequestValidator()
    {
        RuleFor(request => request.Role)
            .Must(role => ClientRoles.TryToStaffRole(role, out _)).WithMessage("Choose a role: admin, teacher, counsellor or accounts.");

        RuleFor(request => request.Area)
            .NotNull().WithMessage("Enter what this person looks after.")
            .MaximumLength(120).WithMessage("The area is too long.");
    }
}

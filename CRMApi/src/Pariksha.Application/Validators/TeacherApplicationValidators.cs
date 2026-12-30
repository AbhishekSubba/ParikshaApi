using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Crm;

namespace Pariksha.Application.Validators;

public sealed class ApplyAsTeacherRequestValidator : AbstractValidator<ApplyAsTeacherRequest>
{
    public ApplyAsTeacherRequestValidator()
    {
        RuleFor(request => request.Qualification)
            .Must(text => (text ?? string.Empty).Trim().Length >= 2).WithMessage("Write your highest qualification, for example M.Sc. Physics.")
            .Must(text => (text ?? string.Empty).Trim().Length <= 120).WithMessage("Use at most 120 characters.");

        RuleFor(request => request.Subjects)
            .Must(text => (text ?? string.Empty).Trim().Length >= 2).WithMessage("Write the subjects you teach.")
            .Must(text => (text ?? string.Empty).Trim().Length <= 200).WithMessage("Use at most 200 characters.");

        RuleFor(request => request.Experience)
            .Must(text => (text ?? string.Empty).Trim().Length <= 1000).WithMessage("Use at most 1000 characters.");

        RuleFor(request => request.Phone)
            .Must(phone => PhoneNumbers.TryNormalize(phone, out _)).WithMessage("Enter a 10-digit mobile number that starts with 6, 7, 8 or 9.")
            .When(request => !string.IsNullOrWhiteSpace(request.Phone));
    }
}

public sealed class RejectTeacherRequestValidator : AbstractValidator<RejectTeacherRequest>
{
    public RejectTeacherRequestValidator()
    {
        RuleFor(request => request.Note)
            .Must(note => !string.IsNullOrWhiteSpace(note)).WithMessage("Write a short reason. The person will read it.")
            .Must(note => (note ?? string.Empty).Trim().Length <= 1000).WithMessage("Use at most 1000 characters.");
    }
}

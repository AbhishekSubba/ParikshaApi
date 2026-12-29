using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Validators;

internal static class NameRules
{
    /// <summary>A subject or topic name: something to read, not too long.</summary>
    public static IRuleBuilderOptions<T, string> ValidName<T>(this IRuleBuilder<T, string> rule, string what) =>
        rule
            .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage($"Enter the {what} name.")
            .Must(name => name is null || name.Trim().Length <= QuestionLimits.MaxNameLength)
            .WithMessage($"The {what} name can have at most {QuestionLimits.MaxNameLength} letters.");
}

public sealed class CreateSubjectRequestValidator : AbstractValidator<CreateSubjectRequest>
{
    public CreateSubjectRequestValidator()
    {
        RuleFor(request => request.Exam)
            .Must(ExamFamilies.IsValid).WithMessage("Choose an exam: JEE, NEET, UPSC, SSC or Banking.");

        RuleFor(request => request.Name).ValidName("subject");
    }
}

public sealed class CreateTopicRequestValidator : AbstractValidator<CreateTopicRequest>
{
    public CreateTopicRequestValidator()
    {
        RuleFor(request => request.Name).ValidName("topic");
    }
}

public sealed class RenameRequestValidator : AbstractValidator<RenameRequest>
{
    public RenameRequestValidator()
    {
        RuleFor(request => request.Name).ValidName("new");
    }
}

public sealed class SetTeacherSubjectsRequestValidator : AbstractValidator<SetTeacherSubjectsRequest>
{
    public SetTeacherSubjectsRequestValidator()
    {
        RuleFor(request => request.SubjectIds)
            .NotNull().WithMessage("Send the list of subjects. An empty list removes the limit.")
            .Must(ids => ids is null || ids.Count <= 200).WithMessage("A teacher can be limited to at most 200 subjects.")
            .Must(ids => ids is null || ids.All(id => id != Guid.Empty)).WithMessage("One of the subjects is not valid.");
    }
}

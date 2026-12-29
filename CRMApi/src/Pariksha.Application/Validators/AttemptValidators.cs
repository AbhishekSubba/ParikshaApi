using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Attempts;

namespace Pariksha.Application.Validators;

public sealed class StartAttemptRequestValidator : AbstractValidator<StartAttemptRequest>
{
    public StartAttemptRequestValidator()
    {
        RuleFor(request => request.Language)
            .Must(language => AttemptLanguages.IsValid(language))
            .WithMessage("Choose English (en) or Hindi (hi).");
    }
}

/// <summary>One answer. What it may hold; whether the question is on the test is the database's check.</summary>
public sealed class AttemptAnswerValidator : AbstractValidator<AttemptAnswerDto>
{
    public AttemptAnswerValidator()
    {
        RuleFor(answer => answer.QuestionId).NotEmpty().WithMessage("Send the question id.");

        RuleFor(answer => answer.SelectedKeys)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Send the selected keys, or an empty list.")
            .Must(keys => keys.All(OptionKeys.IsValid)).WithMessage("Option keys run from A to F.")
            .Must(keys => keys.Distinct(StringComparer.Ordinal).Count() == keys.Count).WithMessage("Each option can be chosen once.");

        RuleFor(answer => answer.NumericText)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Send the numeric text, or an empty string.")
            .MaximumLength(AttemptLimits.MaxNumericTextLength).WithMessage($"A numeric answer has at most {AttemptLimits.MaxNumericTextLength} characters.");

        RuleFor(answer => answer.Status)
            .Must(status => PaletteStatuses.IsValid(status))
            .WithMessage("Use not-visited, not-answered, answered, marked or answered-marked.");

        RuleFor(answer => answer.TimeSpentSeconds)
            .InclusiveBetween(0, AttemptLimits.MaxTimeSpentSeconds).WithMessage("Time spent is a number of seconds from 0 to 86400.");

        RuleFor(answer => answer.Seq)
            .GreaterThanOrEqualTo(0).WithMessage("The save number cannot be negative.")
            .When(answer => answer.Seq.HasValue);
    }
}

public sealed class SaveAnswersRequestValidator : AbstractValidator<SaveAnswersRequest>
{
    public SaveAnswersRequestValidator()
    {
        RuleFor(request => request.Answers)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Send the answers, or an empty list.")
            .Must(answers => answers.Count <= AttemptLimits.MaxAnswersPerRequest)
            .WithMessage($"Send at most {AttemptLimits.MaxAnswersPerRequest} answers at a time.")
            .Must(NoQuestionTwice).WithMessage("Each question can be sent once.");

        RuleForEach(request => request.Answers).SetValidator(new AttemptAnswerValidator());

        RuleFor(request => request.TabSwitchCount)
            .InclusiveBetween(0, AttemptLimits.MaxTabSwitchCount).WithMessage("The tab switch count is from 0 to 1000.");
    }

    internal static bool NoQuestionTwice(IReadOnlyList<AttemptAnswerDto> answers) =>
        answers.Select(answer => answer.QuestionId).Distinct().Count() == answers.Count;
}

public sealed class SubmitAttemptRequestValidator : AbstractValidator<SubmitAttemptRequest>
{
    public SubmitAttemptRequestValidator()
    {
        RuleFor(request => request.Answers)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Send the answers, or an empty list.")
            .Must(answers => answers.Count <= AttemptLimits.MaxAnswersPerRequest)
            .WithMessage($"Send at most {AttemptLimits.MaxAnswersPerRequest} answers at a time.")
            .Must(SaveAnswersRequestValidator.NoQuestionTwice).WithMessage("Each question can be sent once.");

        RuleForEach(request => request.Answers).SetValidator(new AttemptAnswerValidator());

        RuleFor(request => request.TabSwitchCount)
            .InclusiveBetween(0, AttemptLimits.MaxTabSwitchCount).WithMessage("The tab switch count is from 0 to 1000.");

        RuleFor(request => request.Reason)
            .Must(reason => SubmitReasons.IsValid(reason)).WithMessage("Use student, timeout or tab-limit.");
    }
}

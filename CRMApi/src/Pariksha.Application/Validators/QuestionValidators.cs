using System.Globalization;
using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Validators;

/// <summary>The part of a save request that is not the question: the status, and that there is a question.</summary>
public sealed class SaveQuestionRequestValidator : AbstractValidator<SaveQuestionRequest>
{
    public SaveQuestionRequestValidator()
    {
        RuleFor(request => request.Question)
            .NotNull().WithMessage("Send the question.");

        RuleFor(request => request.Status)
            .Must(status => status is QuestionStatuses.Draft or QuestionStatuses.Published)
            .WithMessage("Choose draft or published.");
    }
}

/// <summary>
/// The shape of a question: values that are valid on their own. Whether a published question is complete is
/// the checklist's job, and whether the subject exists is the service's, because both need more than the request.
/// The input has already been through <c>Normalized()</c>, so nothing here is null.
/// </summary>
public sealed class QuestionInputValidator : AbstractValidator<QuestionInputDto>
{
    public QuestionInputValidator()
    {
        RuleFor(question => question.Exam)
            .Must(ExamFamilies.IsValid).WithMessage("Choose an exam: JEE, NEET, UPSC, SSC or Banking.");

        RuleFor(question => question.Subject)
            .NotEmpty().WithMessage("Choose a subject.")
            .MaximumLength(QuestionLimits.MaxNameLength).WithMessage("The subject name is too long.");

        RuleFor(question => question.Topic)
            .NotEmpty().WithMessage("Choose a topic.")
            .MaximumLength(QuestionLimits.MaxNameLength).WithMessage("The topic name is too long.");

        RuleFor(question => question.Type)
            .Must(QuestionTypes.IsValid).WithMessage("Choose a type: single, multiple, numerical or passage.");

        RuleFor(question => question.Difficulty)
            .Must(Difficulties.IsValid).WithMessage("Choose a difficulty: easy, medium or hard.");

        RuleFor(question => question.Stem.Html)
            .MaximumLength(QuestionLimits.MaxHtmlLength).WithMessage("The question text is too long.");

        RuleFor(question => question.Solution.Html)
            .MaximumLength(QuestionLimits.MaxHtmlLength).WithMessage("The solution is too long.");

        RuleFor(question => question.Marking.Correct)
            .InclusiveBetween(QuestionLimits.MinMarks, QuestionLimits.MaxMarks)
            .WithMessage($"Marks for a right answer must be from {Inv(QuestionLimits.MinMarks)} to {Inv(QuestionLimits.MaxMarks)}.")
            .Must(HasAtMostTwoDecimals).WithMessage("Use at most two decimals.");

        RuleFor(question => question.Marking.Wrong)
            .Must(wrong => Math.Abs(wrong) <= QuestionLimits.MaxLost)
            .WithMessage($"Marks lost for a wrong answer must be from 0 to {Inv(QuestionLimits.MaxLost)}.")
            .Must(HasAtMostTwoDecimals).WithMessage("Use at most two decimals.");

        // Single, multiple and passage questions have the four options A to D, each once.
        RuleFor(question => question.Options)
            .Must(options => options.Select(option => option.Key).OrderBy(key => key, StringComparer.Ordinal)
                .SequenceEqual(OptionKeys.Standard))
            .WithMessage("Send four options, A, B, C and D.")
            .When(question => QuestionTypes.IsValid(question.Type) && QuestionTypes.UsesOptions(question.Type));

        RuleForEach(question => question.Options)
            .Must(option => option.Text.Html.Length <= QuestionLimits.MaxHtmlLength)
            .WithMessage("This option is too long.")
            .When(question => QuestionTypes.UsesOptions(question.Type));

        RuleFor(question => question.CorrectKeys)
            .Must(keys => keys.All(key => OptionKeys.Standard.Contains(key)))
            .WithMessage("The correct answer must be A, B, C or D.")
            .Must(keys => keys.Distinct(StringComparer.Ordinal).Count() == keys.Count)
            .WithMessage("Each correct option can be listed once.")
            .Must((question, keys) => question.Type == QuestionTypes.Multiple || keys.Count <= 1)
            .WithMessage("This type of question has one correct option.")
            .When(question => QuestionTypes.UsesOptions(question.Type));

        When(question => question.Type == QuestionTypes.Numerical && question.NumericAnswer is not null, () =>
        {
            RuleFor(question => question.NumericAnswer!.Value)
                .Must(value => double.IsFinite(value) && Math.Abs(value) < 1e300)
                .WithMessage("The numeric answer is not a valid number.");

            RuleFor(question => question.NumericAnswer!.Tolerance)
                .Must(tolerance => double.IsFinite(tolerance) && tolerance >= 0 && tolerance < 1e300)
                .WithMessage("The tolerance must be zero or more.");
        });

        RuleFor(question => question.AlternateAnswers)
            .Cascade(CascadeMode.Stop)
            .Must(answers => answers!.Count <= AlternateAnswers.Max).WithMessage($"Add at most {AlternateAnswers.Max} other accepted answers.")
            .Must((question, answers) => answers!.All(answer => AlternateAnswerRules.Fits(question.Type, answer, OptionKeys.Standard)))
            .WithMessage("Another accepted answer needs letters from A to D (one letter unless several options are right), or a number for a numerical question.")
            .Must((question, answers) => !AlternateAnswerRules.RepeatsMain(answers!, question.CorrectKeys, question.NumericAnswer))
            .WithMessage("This is already the correct answer. Another accepted answer has to be a different one.")
            .When(question => question.AlternateAnswers is { Count: > 0 } && QuestionTypes.IsValid(question.Type));

        When(question => question.Figure is not null, () =>
        {
            RuleFor(question => question.Figure!.Src)
                .Must(IsHttpsUrl).WithMessage("The picture needs a link that starts with https://.")
                .MaximumLength(QuestionLimits.MaxFigureUrlLength).WithMessage("The picture link is too long.");

            RuleFor(question => question.Figure!.Alt)
                .NotEmpty().WithMessage("Describe the picture for students who cannot see it.")
                .MaximumLength(QuestionLimits.MaxFigureTextLength).WithMessage("The description is too long.");

            RuleFor(question => question.Figure!.Caption)
                .MaximumLength(QuestionLimits.MaxFigureTextLength).WithMessage("The caption is too long.");
        });

        When(question => question.Type == QuestionTypes.Passage && question.Passage is not null, () =>
        {
            RuleFor(question => question.Passage!.Title)
                .MaximumLength(200).WithMessage("The passage title is too long.");

            RuleFor(question => question.Passage!.Body.Html)
                .MaximumLength(QuestionLimits.MaxHtmlLength).WithMessage("The passage is too long.");
        });
    }

    private static string Inv(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static bool HasAtMostTwoDecimals(decimal value) => decimal.Round(value, 2) == value;

    private static bool IsHttpsUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length > 0;
}

/// <summary>What another accepted answer may look like. The question editor and the key correction use the same rules.</summary>
public static class AlternateAnswerRules
{
    public static bool Fits(string type, AlternateAnswerDto answer, IReadOnlyCollection<string> allowed) =>
        type == QuestionTypes.Numerical ? answer.Keys is null or { Count: 0 } && IsNumber(answer.Numeric) : HasLetters(answer, allowed) && (type == QuestionTypes.Multiple || answer.Keys!.Count == 1);

    /// <summary>Either letters or a number, whatever the question is.</summary>
    public static bool IsWellFormed(AlternateAnswerDto? answer, IReadOnlyCollection<string> allowed) =>
        answer is not null && (answer.Numeric is null ? HasLetters(answer, allowed) : answer.Keys is null or { Count: 0 } && IsNumber(answer.Numeric));

    public static bool RepeatsMain(IReadOnlyList<AlternateAnswerDto> answers, IReadOnlyList<string> correctKeys, NumericAnswerDto? numeric) =>
        answers.Any(answer => answer.Numeric is { } other
            ? numeric is not null && numeric.Value == other.Value && numeric.Tolerance == other.Tolerance
            : correctKeys.Count > 0 && correctKeys.ToHashSet(StringComparer.Ordinal).SetEquals(answer.Keys ?? []));

    private static bool HasLetters(AlternateAnswerDto answer, IReadOnlyCollection<string> allowed) =>
        answer.Numeric is null
        && answer.Keys is { Count: > 0 } keys
        && keys.All(key => allowed.Contains(key))
        && keys.Distinct(StringComparer.Ordinal).Count() == keys.Count;

    private static bool IsNumber(NumericAnswerDto? answer) =>
        answer is not null
        && double.IsFinite(answer.Value) && Math.Abs(answer.Value) < 1e300
        && double.IsFinite(answer.Tolerance) && answer.Tolerance >= 0 && answer.Tolerance < 1e300;
}

public sealed class BulkQuestionRequestValidator : AbstractValidator<BulkQuestionRequest>
{
    public static readonly IReadOnlyList<string> Actions = ["archive", "duplicate", "change-topic"];

    public BulkQuestionRequestValidator()
    {
        RuleFor(request => request.Ids)
            .NotEmpty().WithMessage("Choose at least one question.")
            .Must(ids => ids is null || ids.Count <= QuestionLimits.MaxBulkIds)
            .WithMessage($"Choose at most {QuestionLimits.MaxBulkIds} questions at a time.");

        RuleFor(request => request.Action)
            .Must(action => Actions.Contains(action)).WithMessage("Choose archive, duplicate or change-topic.");

        RuleFor(request => request.Subject)
            .NotEmpty().WithMessage("Choose a subject.")
            .MaximumLength(QuestionLimits.MaxNameLength).WithMessage("The subject name is too long.")
            .When(request => request.Action == "change-topic");

        RuleFor(request => request.Topic)
            .NotEmpty().WithMessage("Choose a topic.")
            .MaximumLength(QuestionLimits.MaxNameLength).WithMessage("The topic name is too long.")
            .When(request => request.Action == "change-topic");
    }
}

public sealed class QuestionQueryValidator : AbstractValidator<QuestionQuery>
{
    public QuestionQueryValidator()
    {
        RuleFor(query => query.Exam)
            .Must(value => IsAllOrOneOf(value, ExamFamilies.All)).WithMessage("Use jee, neet, upsc, ssc or banking.");

        RuleFor(query => query.Type)
            .Must(value => IsAllOrOneOf(value, QuestionTypes.All)).WithMessage("Use single, multiple, numerical or passage.");

        RuleFor(query => query.Difficulty)
            .Must(value => IsAllOrOneOf(value, Difficulties.All)).WithMessage("Use easy, medium or hard.");

        RuleFor(query => query.Status)
            .Must(value => IsAllOrOneOf(value, QuestionStatuses.All)).WithMessage("Use draft, published or archived.");

        RuleFor(query => query.Subject)
            .MaximumLength(QuestionLimits.MaxNameLength).WithMessage("The subject name is too long.");

        RuleFor(query => query.Topic)
            .MaximumLength(QuestionLimits.MaxNameLength).WithMessage("The topic name is too long.");

        RuleFor(query => query.Search)
            .MaximumLength(200).WithMessage("The search is too long.");

        RuleFor(query => query.Page)
            .GreaterThanOrEqualTo(1).WithMessage("The page starts at 1.")
            .When(query => query.Page.HasValue);

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, QuestionLimits.MaxPageSize).WithMessage($"The page size is from 1 to {QuestionLimits.MaxPageSize}.")
            .When(query => query.PageSize.HasValue);
    }

    /// <summary>Nothing, "all" (the React filter's reset value), or one of the allowed words.</summary>
    private static bool IsAllOrOneOf(string? value, IReadOnlyList<string> allowed) =>
        string.IsNullOrWhiteSpace(value) || value == "all" || allowed.Contains(value, StringComparer.Ordinal);
}

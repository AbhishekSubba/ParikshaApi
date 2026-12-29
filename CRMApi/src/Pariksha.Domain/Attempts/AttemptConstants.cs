namespace Pariksha.Domain.Attempts;

/// <summary>Where an attempt stands. The database keeps these two words.</summary>
public static class AttemptStatuses
{
    public const string InProgress = "in_progress";
    public const string Submitted = "submitted";
}

/// <summary>Why an attempt ended. The same three words as the React app's SubmitReason.</summary>
public static class SubmitReasons
{
    /// <summary>The student pressed Submit.</summary>
    public const string Student = "student";

    /// <summary>The clock ran out.</summary>
    public const string Timeout = "timeout";

    /// <summary>The student left the test page too many times.</summary>
    public const string TabLimit = "tab-limit";

    public static bool IsValid(string? value) => value is Student or Timeout or TabLimit;
}

/// <summary>The colour of a question in the question palette. The same five words as the React app.</summary>
public static class PaletteStatuses
{
    public const string NotVisited = "not-visited";
    public const string NotAnswered = "not-answered";
    public const string Answered = "answered";
    public const string Marked = "marked";
    public const string AnsweredMarked = "answered-marked";

    public static bool IsValid(string? value) =>
        value is NotVisited or NotAnswered or Answered or Marked or AnsweredMarked;
}

/// <summary>The languages a test can be taken in.</summary>
public static class AttemptLanguages
{
    public const string English = "en";
    public const string Hindi = "hi";

    public static bool IsValid(string? value) => value is English or Hindi;
}

/// <summary>The letters an option can have.</summary>
public static class OptionKeys
{
    public const int MaxOptions = 6;

    public static bool IsValid(string? value) =>
        value is { Length: 1 } && value[0] is >= 'A' and <= 'F';

    /// <summary>The letter shown for the option at this position: 0 is A, 1 is B.</summary>
    public static string ForPosition(int position)
    {
        if (position < 0 || position >= MaxOptions)
        {
            throw new ArgumentOutOfRangeException(nameof(position), position, "An option has a letter from A to F.");
        }

        return ((char)('A' + position)).ToString();
    }

    /// <summary>The position of a letter: A is 0. -1 when it is not a letter from A to F.</summary>
    public static int PositionOf(string? key) => IsValid(key) ? key![0] - 'A' : -1;
}

/// <summary>Limits on what one save or submit may carry. They stop a broken or hostile browser, and are far above real use.</summary>
public static class AttemptLimits
{
    /// <summary>Questions in one request. The largest real paper has about 300.</summary>
    public const int MaxAnswersPerRequest = 600;

    /// <summary>A typed numerical answer, such as "-12345.678".</summary>
    public const int MaxNumericTextLength = 40;

    /// <summary>Twenty-four hours on one question is more than any test allows.</summary>
    public const int MaxTimeSpentSeconds = 86_400;

    public const int MaxTabSwitchCount = 1_000;
}

/// <summary>How a student who is not allowed to start is told why, in the brief's reason field.</summary>
public static class StartReasons
{
    public const string Ok = "ok";
    public const string NotOpenYet = "not_open_yet";
    public const string Closed = "closed";
    public const string NotEntitled = "not_entitled";
    public const string LimitReached = "limit_reached";
    public const string NoQuestions = "no_questions";
    public const string NotFound = "not_found";
}

namespace Pariksha.Domain.Content;

/// <summary>The limits of a spreadsheet upload. They protect the server and keep the preview quick.</summary>
public static class ImportLimits
{
    public const int MaxFileMegabytes = 10;

    public const long MaxFileBytes = MaxFileMegabytes * 1024L * 1024L;

    /// <summary>Rows with something in them, not counting the header.</summary>
    public const int MaxRows = 5000;

    /// <summary>Problems kept for the screen and the report. The row counts stay exact beyond this.</summary>
    public const int MaxStoredErrors = 2000;

    /// <summary>How long a checked sheet waits for the person to confirm it.</summary>
    public const int ExpiryHours = 24;
}

public static class QuestionLimits
{
    public const decimal MinMarks = 0.25m;
    public const decimal MaxMarks = 20m;
    public const decimal MaxLost = 20m;

    public const int MaxBulkIds = 500;
    public const int MaxNameLength = 80;
    public const int MaxHtmlLength = 50_000;
    public const int MaxFigureUrlLength = 2000;
    public const int MaxFigureTextLength = 250;

    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
}

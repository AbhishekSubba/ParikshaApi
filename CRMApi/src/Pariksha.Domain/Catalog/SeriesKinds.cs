namespace Pariksha.Domain.Catalog;

/// <summary>What a series holds: new tests that are sold, or the papers of earlier years, which are free for everyone.</summary>
public static class SeriesKinds
{
    public const string TestSeries = "test-series";
    public const string PreviousYear = "previous-year";

    public static bool IsValid(string? value) => value is TestSeries or PreviousYear;
}

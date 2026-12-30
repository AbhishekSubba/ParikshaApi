using System.Globalization;
using System.Text.Json;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Results;

namespace Pariksha.Application.Results;

/// <summary>Turns what the home routines return into what the student's screens show. No database in here, so it can be tested alone.</summary>
public static class StudentHomeBuilder
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static StudentTestDto ToDto(StudentTestRecord test) => new()
    {
        Id = test.Id,
        SeriesId = test.SeriesId,
        SeriesLabel = test.SeriesLabel,
        Name = test.Name,
        Kind = test.Kind,
        Status = test.Status,
        OpensAt = test.OpensAt,
        DurationMinutes = test.DurationMinutes,
        TotalMarks = test.TotalMarks,
        AttemptId = test.AttemptId,
        Score = test.Score,
        Percentile = test.Percentile,
    };

    /// <summary>The test to take next: the soonest one that is open or about to open and has not been started.</summary>
    public static StudentTestRecord? NextTest(IEnumerable<StudentTestRecord> tests) =>
        tests
            .Where(test => test.Status is StudentTestStatuses.Live or StudentTestStatuses.Upcoming && test.OpensAt.HasValue)
            .OrderBy(test => test.OpensAt)
            .ThenBy(test => test.Name, StringComparer.Ordinal)
            .FirstOrDefault();

    public static IReadOnlyList<EnrolledSeriesDto> BuildSeries(
        IReadOnlyList<StudentSeriesRecord> subscriptions,
        IReadOnlyList<StudentTestRecord> tests,
        IReadOnlyList<PercentilePointRecord> percentiles)
    {
        var percentileOf = percentiles.ToDictionary(point => point.TestId, point => point.Percentile);

        return subscriptions
            .Select(subscription =>
            {
                var inSeries = tests.Where(test => test.SeriesId == subscription.SeriesId).ToList();
                var seen = inSeries.Where(test => percentileOf.ContainsKey(test.Id)).Select(test => percentileOf[test.Id]).ToList();
                var next = inSeries
                    .Where(test => test.Status != StudentTestStatuses.Completed && test.OpensAt.HasValue)
                    .OrderBy(test => test.OpensAt)
                    .ThenBy(test => test.Name, StringComparer.Ordinal)
                    .FirstOrDefault();

                return new EnrolledSeriesDto
                {
                    Id = subscription.SeriesId,
                    Name = subscription.Name,
                    CompletedTests = inSeries.Count(test => test.Status == StudentTestStatuses.Completed),
                    TotalTests = inSeries.Count,
                    ValidTill = IndiaTime.DayOf(subscription.ValidUntil),
                    AvgPercentile = seen.Count == 0 ? null : Math.Round(seen.Average(), 1, MidpointRounding.AwayFromZero),
                    Next = next is null ? null : new NextTestDto { Name = next.Name, Status = next.Status, OpensAt = next.OpensAt },
                };
            })
            .ToList();
    }

    /// <summary>The last seven percentiles, oldest first, labelled T1 to T7.</summary>
    public static IReadOnlyList<PercentilePointDto> Trend(IReadOnlyList<PercentilePointRecord> percentiles) =>
        percentiles
            .OrderBy(point => point.SubmittedAt)
            .TakeLast(ResultLimits.TrendPoints)
            .Select((point, index) => new PercentilePointDto { Label = $"T{index + 1}", Value = Math.Round(point.Percentile, 1, MidpointRounding.AwayFromZero) })
            .ToList();

    /// <summary>The last point minus the one before it. Null with fewer than two points.</summary>
    public static decimal? Change(IReadOnlyList<PercentilePointDto> trend) =>
        trend.Count < 2 ? null : Math.Round(trend[^1].Value - trend[^2].Value, 1, MidpointRounding.AwayFromZero);

    public static decimal? AveragePercentile(IReadOnlyList<PercentilePointRecord> percentiles) =>
        percentiles.Count == 0 ? null : Math.Round(percentiles.Average(point => point.Percentile), 1, MidpointRounding.AwayFromZero);

    public static BookmarkDto ToDto(StudentBookmarkRecord bookmark) => new()
    {
        Id = bookmark.Id,
        QuestionId = bookmark.QuestionId,
        Subject = bookmark.Subject,
        Topic = bookmark.Topic,
        StemPreview = PlainText.Preview(bookmark.StemText, ResultLimits.StemPreviewLength),
        Source = $"{bookmark.TestName} · Q{bookmark.QuestionNumber}",
        Outcome = bookmark.Outcome == QuestionOutcomes.Correct ? "correct" : bookmark.Outcome == QuestionOutcomes.Skipped ? "skipped" : "wrong",
        CorrectAnswer = CorrectAnswerText(bookmark),
        Solution = PlainText.FromHtml(bookmark.SolutionHtml),
    };

    /// <summary>The right answer as plain text: the numerical answer, or the text of each right option. Other accepted answers follow after "or".</summary>
    public static string CorrectAnswerText(StudentBookmarkRecord bookmark)
    {
        var others = JsonSerializer.Deserialize<List<BookmarkAlternate>>(bookmark.AlternateAnswers, Json) ?? new List<BookmarkAlternate>();
        return string.Join(" or ", others.Select(TextOf).Prepend(MainAnswerText(bookmark)).Where(text => text.Length > 0));
    }

    private static string TextOf(BookmarkAlternate other) => other.Answer is { } number ? NumberText(number) : TextOf(other.Html ?? []);

    private static string TextOf(IEnumerable<string> options) => string.Join("; ", options.Select(PlainText.FromHtml).Where(text => text.Length > 0));

    private static string NumberText(double number) => number.ToString("0.################", CultureInfo.InvariantCulture);

    private static string MainAnswerText(StudentBookmarkRecord bookmark)
    {
        if (bookmark.NumericAnswer is { } numeric)
        {
            return NumberText(numeric);
        }

        var options = JsonSerializer.Deserialize<List<BookmarkOption>>(bookmark.CorrectOptions, Json) ?? new List<BookmarkOption>();
        return TextOf(options.Select(option => option.Html));
    }

    public static StudentProfileDto ToDto(StudentProfileRecord profile) => new()
    {
        Id = profile.Id,
        Name = profile.FullName,
        Email = profile.Email,
        Phone = profile.Phone,
        City = profile.City,
        BatchName = profile.BatchName,
        Preferences = ToPreferences(profile),
    };

    public static StudentPreferencesDto ToPreferences(StudentProfileRecord profile) => new()
    {
        QuestionLanguage = profile.QuestionLanguage,
        WhatsappReminders = profile.WhatsappReminders,
        ShowNameOnLeaderboard = profile.ShowNameOnLeaderboard,
        WeeklyEmail = profile.WeeklyEmail,
    };

    internal sealed record BookmarkOption(string Key, string Html);

    internal sealed record BookmarkAlternate(List<string>? Html, double? Answer);
}

/// <summary>The four words the React app uses for where a test stands for a student.</summary>
public static class StudentTestStatuses
{
    public const string Upcoming = "upcoming";
    public const string Live = "live";
    public const string InProgress = "in-progress";
    public const string Completed = "completed";
}

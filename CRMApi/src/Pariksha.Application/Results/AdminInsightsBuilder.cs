using Pariksha.Application.Dtos;
using Pariksha.Domain.Results;

namespace Pariksha.Application.Results;

/// <summary>Builds the admin home and analytics DTOs from the routine rows. No database in here.</summary>
public static class AdminInsightsBuilder
{
    /// <summary>The pages of the React app that the attention list points at.</summary>
    public static class Paths
    {
        public const string QuestionImport = "/admin/questions/import";

        /// <summary>The count covers every kind of report, so the page opens with every kind shown.</summary>
        public const string QuestionIssues = "/admin/question-issues?category=all";
        public const string Tests = "/admin/tests";

        public static string TestBuilder(Guid testId) => $"/admin/tests/{testId}";
        public static string DraftTests => $"{Tests}?status=draft";
    }

    public static IReadOnlyList<AttentionItemDto> Attention(AttentionRow row)
    {
        var items = new List<AttentionItemDto>();

        if (row.FailedImportRows > 0)
        {
            items.Add(new AttentionItemDto { Id = "att-import", Kind = "import-errors", Count = row.FailedImportRows, To = Paths.QuestionImport });
        }

        if (row.ReportedQuestions > 0)
        {
            items.Add(new AttentionItemDto { Id = "att-reports", Kind = "reported-questions", Count = row.ReportedQuestions, To = Paths.QuestionIssues });
        }

        if (row.IncompleteTestId is { } testId && row.IncompleteMissing is > 0)
        {
            items.Add(new AttentionItemDto
            {
                Id = $"att-incomplete-{testId}",
                Kind = "test-incomplete",
                Count = row.IncompleteMissing.Value,
                Subject = row.IncompleteTestName,
                Section = row.IncompleteSection,
                OpensAt = row.IncompleteOpensAt,
                To = Paths.TestBuilder(testId),
            });
        }

        if (row.DraftCount > 0)
        {
            items.Add(new AttentionItemDto { Id = "att-drafts", Kind = "draft-tests", Count = row.DraftCount, Subject = row.DraftLatestBy, To = Paths.DraftTests });
        }

        return items;
    }

    /// <summary>The width of a band and where the first one starts: what the routine needs to count students.</summary>
    public static (decimal Width, decimal Origin) Axis(decimal totalMarks, decimal lowestScore)
    {
        var width = ScoreBands.Width(totalMarks);
        return (width, ScoreBands.Origin(lowestScore, width));
    }

    /// <summary>
    /// Equal bands of the test's marks, with a count for each, empty bands included. The routine counted students by
    /// band number from the same width and origin; a score on the top edge is counted in the last band.
    /// </summary>
    public static IReadOnlyList<ScoreBucketDto> Distribution(decimal totalMarks, ScoreRangeRow range, IReadOnlyList<DistributionRow> counted)
    {
        var bands = ScoreBands.Build(totalMarks, range.Lowest, range.Highest);

        var counts = new int[bands.Count];
        foreach (var row in counted)
        {
            counts[Math.Clamp(row.Bucket, 0, bands.Count - 1)] += row.Students;
        }

        return bands
            .Select((band, index) => new ScoreBucketDto { From = band.From, To = band.To, Count = counts[index] })
            .ToList();
    }

    public static TestAnalyticsDto Analytics(
        Guid testId,
        AnalyticsSummaryRow summary,
        IReadOnlyList<ScoreBucketDto> distribution,
        IReadOnlyList<SubjectAverageRow> subjects,
        IReadOnlyList<HardQuestionRow> hardest) => new()
    {
        TestId = testId,
        TestName = summary.TestName,
        HeldOn = summary.HeldOn,
        Registered = summary.Registered,
        Attempted = summary.Attempted,
        TotalMarks = summary.TotalMarks,
        AverageScore = summary.AverageScore,
        MedianScore = summary.MedianScore,
        HighestScore = summary.HighestScore,
        TopperName = summary.TopperName ?? string.Empty,
        TopperCity = summary.TopperCity ?? string.Empty,
        MedianTimeSeconds = summary.MedianTimeSeconds,
        DurationMinutes = summary.DurationMinutes,
        Distribution = distribution,
        SubjectAverages = subjects.Select(subject => new SubjectAverageDto { Name = subject.Name, Average = subject.Average, Max = subject.MaxScore }).ToList(),
        Hardest = hardest
            .Select(question => new HardQuestionDto
            {
                QuestionId = question.QuestionId,
                Number = question.Number,
                StemShort = question.StemShort,
                Subject = question.Subject,
                Topic = question.Topic,
                CorrectPercent = question.CorrectPercent,
                AverageTimeSeconds = question.AverageTimeSeconds,
            })
            .ToList(),
    };
}

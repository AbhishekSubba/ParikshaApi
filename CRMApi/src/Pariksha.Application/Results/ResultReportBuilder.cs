using System.Text.Json;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Domain.Attempts;
using Pariksha.Domain.Results;
using AlternateAnswers = Pariksha.Domain.Content.AlternateAnswers;

namespace Pariksha.Application.Results;

/// <summary>
/// Puts the stored score and the paper together into the report a student reads. The paper is shown the way that
/// student saw it: the questions in their order, the options in theirs, lettered from the top. The score is stored in
/// each question's own letters, so every letter goes back through <see cref="PaperShuffle"/> before it is shown.
/// </summary>
public static class ResultReportBuilder
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static ResultReportDto Build(
        ResultSummaryRecord summary,
        PositionRow position,
        IReadOnlyList<AttemptSectionResultRow> sections,
        IReadOnlyList<AttemptQuestionResultRow> results,
        IReadOnlyList<ResultReviewRow> review,
        IReadOnlyList<SectionAverageRecord> averages,
        IReadOnlyList<BookmarkIdRow> bookmarks)
    {
        var questions = BuildQuestions(summary, results, review, bookmarks);

        var averageOf = averages.ToDictionary(average => average.SectionId, average => average.Average);
        var counted = results.Where(result => result.Counted).Select(result => result.QuestionId).ToHashSet();
        var byQuestion = review.ToDictionary(row => row.QuestionId);
        var outcomes = results.ToDictionary(result => result.QuestionId, result => result.Outcome);

        var topics = TopicInsights.Group(
            counted
                .Where(byQuestion.ContainsKey)
                .Select(id => (byQuestion[id].Subject, byQuestion[id].Topic, outcomes[id] == QuestionOutcomes.Correct)));

        return new ResultReportDto
        {
            AttemptId = summary.AttemptId,
            TestId = summary.TestId,
            TestName = summary.TestName,
            SeriesId = summary.SeriesId,
            SeriesLabel = summary.SeriesLabel,
            SeriesName = summary.SeriesName,
            StartedAt = summary.StartedAt,
            SubmittedAt = summary.SubmittedAt ?? summary.StartedAt,
            SubmitReason = summary.SubmitReason ?? SubmitReasons.Student,
            TabSwitchCount = summary.TabSwitchCount,
            DurationMinutes = summary.DurationMinutes,
            TimeTakenSeconds = summary.TimeTakenSeconds ?? 0,
            Score = summary.Score ?? 0,
            MaxScore = summary.MaxScore ?? 0,
            MarksGained = summary.MarksGained ?? 0,
            MarksLost = summary.MarksLost ?? 0,
            Rank = position.Rank,
            TotalStudents = position.Total,
            Percentile = position.Percentile,
            Accuracy = summary.Accuracy ?? 0,
            TotalQuestions = summary.TotalQuestions ?? 0,
            Attempted = summary.Attempted ?? 0,
            Correct = summary.Correct ?? 0,
            Partial = summary.Partial ?? 0,
            Wrong = summary.Wrong ?? 0,
            Skipped = summary.Skipped ?? 0,
            Sections = sections
                .Select(section => new ResultSectionDto
                {
                    Id = section.SectionId,
                    Name = section.Name,
                    Score = section.Score,
                    MaxScore = section.MaxScore,
                    BatchAverage = averageOf.GetValueOrDefault(section.SectionId),
                    Correct = section.Correct,
                    Partial = section.Partial,
                    Wrong = section.Wrong,
                    Skipped = section.Skipped,
                    TimeSeconds = section.TimeSeconds,
                })
                .ToList(),
            StrongTopics = TopicInsights.Strongest(topics).Select(ToDto).ToList(),
            WeakTopics = TopicInsights.Weakest(topics).Select(ToDto).ToList(),
            Questions = questions,
            Passages = BuildPassages(review),
        };
    }

    /// <summary>
    /// The questions in the order this student met them. When the test hides its answers the right answer and the
    /// solution are left empty, but the student's own answer and how it went are still there.
    /// </summary>
    public static IReadOnlyList<ReviewQuestionDto> BuildQuestions(
        ResultSummaryRecord summary,
        IReadOnlyList<AttemptQuestionResultRow> results,
        IReadOnlyList<ResultReviewRow> review,
        IReadOnlyList<BookmarkIdRow> bookmarks)
    {
        var authored = review
            .OrderBy(row => row.SectionOrder)
            .ThenBy(row => row.DisplayOrder)
            .ThenBy(row => row.QuestionId)
            .ToList();
        var byId = authored.ToDictionary(row => row.QuestionId);

        var slots = authored.Select(row => new PaperSlot(row.QuestionId, row.SectionId, row.PassageId)).ToList();
        var shown = PaperShuffle.QuestionOrder(summary.PaperSeed, slots, summary.ShuffleQuestions);

        var resultOf = results.ToDictionary(result => result.QuestionId);
        var bookmarkOf = bookmarks.ToDictionary(bookmark => bookmark.QuestionId, bookmark => bookmark.BookmarkId);

        var questions = new List<ReviewQuestionDto>(shown.Count);
        for (var i = 0; i < shown.Count; i++)
        {
            var row = byId[shown[i].QuestionId];
            resultOf.TryGetValue(row.QuestionId, out var result);
            questions.Add(BuildQuestion(summary, row, result, i + 1, bookmarkOf.GetValueOrDefault(row.QuestionId)));
        }

        return questions;
    }

    /// <summary>The place of one question in the paper a student saw, from 1. Zero when the question is not on the paper.</summary>
    public static int NumberOf(ResultSummaryRecord summary, IReadOnlyList<ResultReviewRow> review, Guid questionId)
    {
        var authored = review
            .OrderBy(row => row.SectionOrder)
            .ThenBy(row => row.DisplayOrder)
            .ThenBy(row => row.QuestionId)
            .ToList();

        var slots = authored.Select(row => new PaperSlot(row.QuestionId, row.SectionId, row.PassageId)).ToList();
        var shown = PaperShuffle.QuestionOrder(summary.PaperSeed, slots, summary.ShuffleQuestions);

        for (var i = 0; i < shown.Count; i++)
        {
            if (shown[i].QuestionId == questionId)
            {
                return i + 1;
            }
        }

        return 0;
    }

    private static ReviewQuestionDto BuildQuestion(
        ResultSummaryRecord summary,
        ResultReviewRow row,
        AttemptQuestionResultRow? result,
        int number,
        Guid bookmarkId)
    {
        var isNumerical = row.Type == ScoredQuestionTypes.Numerical;
        var own = isNumerical
            ? new List<ReviewOption>()
            : JsonSerializer.Deserialize<List<ReviewOption>>(row.Options, Json) ?? new List<ReviewOption>();
        var ownKeys = own.Select(option => option.Key).ToList();

        // Element 0 is the author's option that this student saw as A.
        var order = ReviewLetters.ShownOrder(summary.PaperSeed, row.QuestionId, own.Count, summary.ShuffleOptions);
        var options = new List<QuestionOptionDto>(order.Length);
        for (var position = 0; position < order.Length; position++)
        {
            options.Add(new QuestionOptionDto
            {
                Key = OptionKeys.ForPosition(position),
                Text = new RichTextDto { Html = own[order[position]].Html },
            });
        }

        var showAnswers = summary.ShowAnswersAfterTest;
        IReadOnlyList<string> correctKeys = showAnswers && !isNumerical
            ? ReviewLetters.ToShown(summary.PaperSeed, row.QuestionId, ownKeys, summary.ShuffleOptions, own.Where(option => option.Correct).Select(option => option.Key))
            : Array.Empty<string>();

        var alternates = showAnswers
            ? AlternateAnswers.Parse(row.AlternateAnswers)
                .Select(answer => answer.Value is null
                    ? new AlternateAnswerDto { Keys = ReviewLetters.ToShown(summary.PaperSeed, row.QuestionId, ownKeys, summary.ShuffleOptions, answer.Keys) }
                    : answer.ToDto())
                .ToList()
            : [];

        return new ReviewQuestionDto
        {
            Id = row.QuestionId,
            Number = number,
            SectionId = row.SectionId,
            Subject = row.Subject,
            Topic = row.Topic,
            Type = row.Type,
            Difficulty = row.Difficulty,
            Marking = new AttemptMarkingDto
            {
                Correct = row.MarksCorrect,
                Wrong = row.MarksNegative == 0 ? 0 : -row.MarksNegative,
                PartialPerOption = row.PartialPerOption,
            },
            Stem = new RichTextDto { Html = row.StemHtml },
            Options = options,
            PassageId = row.PassageId,
            Figure = string.IsNullOrWhiteSpace(row.FigureUrl)
                ? null
                : new QuestionFigureDto { Src = row.FigureUrl, Alt = row.FigureAlt ?? string.Empty, Caption = row.FigureCaption },
            Language = AttemptLanguages.English,
            CorrectKeys = correctKeys,
            NumericAnswer = showAnswers && isNumerical && row.NumericAnswer is { } answer
                ? new NumericAnswerDto { Value = answer, Tolerance = row.NumericTolerance ?? 0 }
                : null,
            AlternateAnswers = alternates.Count == 0 ? null : alternates,
            MarksToAll = showAnswers && row.MarksToAll,
            Solution = new RichTextDto { Html = showAnswers ? row.SolutionHtml : string.Empty },
            YourKeys = result is null || isNumerical
                ? Array.Empty<string>()
                : ReviewLetters.ToShown(summary.PaperSeed, row.QuestionId, ownKeys, summary.ShuffleOptions, result.SelectedKeys),
            YourNumeric = result?.NumericText ?? string.Empty,
            Outcome = result?.Outcome ?? QuestionOutcomes.Skipped,
            Marks = result?.Marks ?? 0,
            TimeSeconds = result?.TimeSeconds ?? 0,
            BookmarkId = bookmarkId == Guid.Empty ? null : bookmarkId,
        };
    }

    private static List<AttemptPassageDto> BuildPassages(IReadOnlyList<ResultReviewRow> review) =>
        review
            .Where(row => row.PassageId.HasValue)
            .GroupBy(row => row.PassageId!.Value)
            .Select(group => new AttemptPassageDto
            {
                Id = group.Key,
                Title = group.First().PassageTitle ?? string.Empty,
                Body = new RichTextDto { Html = group.First().PassageHtml ?? string.Empty },
            })
            .ToList();

    private static ResultTopicDto ToDto(TopicScore topic) => new()
    {
        Subject = topic.Subject,
        Topic = topic.Topic,
        Correct = topic.Correct,
        Total = topic.Total,
        Accuracy = topic.Accuracy,
    };

    internal sealed record ReviewOption(string Key, string Html, bool Correct);
}

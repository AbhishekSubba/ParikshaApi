using System.Text.Json;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Attempts;

namespace Pariksha.Application.Attempts;

/// <summary>
/// Turns the stored paper into what one student's browser receives: the questions shuffled for this attempt, the
/// options lettered A, B, C from the top, and nothing of the answer key. The input rows carry no key to begin with.
/// Module 5 must read an attempt back through the same <see cref="PaperShuffle"/> calls, or the letters will not line up.
/// </summary>
public static class AttemptSessionBuilder
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static AttemptSessionDto Build(
        AttemptRecord attempt,
        IReadOnlyList<PaperRow> paper,
        IReadOnlyList<SavedAnswerRecord> saved,
        DateTimeOffset now)
    {
        var authored = paper
            .OrderBy(row => row.SectionOrder)
            .ThenBy(row => row.DisplayOrder)
            .ThenBy(row => row.QuestionId)
            .ToList();
        var rows = authored.ToDictionary(row => row.QuestionId);

        var slots = authored.Select(row => new PaperSlot(row.QuestionId, row.SectionId, row.PassageId)).ToList();
        var shown = PaperShuffle.QuestionOrder(attempt.PaperSeed, slots, attempt.ShuffleQuestions);

        var questions = new List<AttemptQuestionDto>(shown.Count);
        foreach (var slot in shown)
        {
            questions.Add(BuildQuestion(attempt, rows[slot.QuestionId], questions.Count + 1));
        }

        var sections = questions
            .GroupBy(question => question.SectionId)
            .Select(group => new AttemptSectionDto
            {
                Id = group.Key,
                Name = rows[group.First().Id].SectionName,
                QuestionIds = group.Select(question => question.Id).ToList(),
                MaxAttemptQuestions = BriefBuilder.LimitOf(rows[group.First().Id].MaxAttemptQuestions, group.Count()),
            })
            .ToList();

        var passages = authored
            .Where(row => row.PassageId.HasValue)
            .GroupBy(row => row.PassageId!.Value)
            .Select(group => new AttemptPassageDto
            {
                Id = group.Key,
                Title = group.First().PassageTitle ?? string.Empty,
                Body = new RichTextDto { Html = group.First().PassageHtml ?? string.Empty },
            })
            .ToList();

        var answers = saved
            .Where(answer => rows.ContainsKey(answer.QuestionId))
            .Select(answer => new AttemptAnswerDto
            {
                QuestionId = answer.QuestionId,
                SelectedKeys = answer.SelectedKeys,
                NumericText = answer.NumericText,
                Status = answer.Status,
                TimeSpentSeconds = answer.TimeSpentSeconds,
            })
            .ToList();

        return new AttemptSessionDto
        {
            AttemptId = attempt.AttemptId,
            TestId = attempt.TestId,
            TestName = attempt.TestName,
            SeriesLabel = attempt.SeriesLabel,
            StartedAt = attempt.StartedAt,
            DeadlineAt = attempt.DeadlineAt,
            ServerNow = now,
            DurationMinutes = attempt.DurationMinutes,
            Language = attempt.Language,
            Sections = sections,
            Questions = questions,
            Passages = passages,
            Answers = answers,
            TabSwitchCount = attempt.TabSwitchCount,
            WarnOnTabSwitch = attempt.WarnOnTabSwitch,
            TabSwitchLimit = attempt.TabSwitchLimit,
        };
    }

    private static AttemptQuestionDto BuildQuestion(AttemptRecord attempt, PaperRow row, int number) => new()
    {
        Id = row.QuestionId,
        Number = number,
        SectionId = row.SectionId,
        Type = row.Type,
        Stem = new RichTextDto { Html = row.StemHtml },
        Options = BuildOptions(attempt, row),
        Marking = new AttemptMarkingDto
        {
            Correct = row.MarksCorrect,
            Wrong = row.MarksNegative == 0 ? 0 : -row.MarksNegative,
            PartialPerOption = row.PartialPerOption,
        },
        PassageId = row.PassageId,
        Figure = string.IsNullOrWhiteSpace(row.FigureUrl)
            ? null
            : new QuestionFigureDto { Src = row.FigureUrl, Alt = row.FigureAlt ?? string.Empty, Caption = row.FigureCaption },

        // Questions are stored in English only for now.
        Language = AttemptLanguages.English,
    };

    private static List<QuestionOptionDto> BuildOptions(AttemptRecord attempt, PaperRow row)
    {
        if (row.Type == "numerical")
        {
            return [];
        }

        var own = JsonSerializer.Deserialize<List<PaperOption>>(row.Options, Json) ?? [];
        var order = PaperShuffle.OptionOrder(attempt.PaperSeed, row.QuestionId, own.Count, attempt.ShuffleOptions);

        var options = new List<QuestionOptionDto>(order.Length);
        for (var position = 0; position < order.Length; position++)
        {
            options.Add(new QuestionOptionDto
            {
                Key = OptionKeys.ForPosition(position),
                Text = new RichTextDto { Html = own[order[position]].Html },
            });
        }

        return options;
    }

    internal sealed record PaperOption(string Key, string Html);
}

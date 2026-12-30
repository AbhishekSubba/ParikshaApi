using Pariksha.Application.Dtos;
using Pariksha.Domain.Attempts;

namespace Pariksha.Application.Attempts;

public static class BriefBuilder
{
    private static readonly string[] TypeOrder = ["single", "multiple", "numerical", "passage"];

    /// <summary>
    /// The "Marking and timing" lines: one for each distinct way a type of question is marked in this test. A test
    /// that marks single-answer questions the same in every section has one "single" line. One that marks them
    /// differently in two sections has two, and each says which sections it is about.
    /// </summary>
    public static IReadOnlyList<MarkingLineDto> MarkingLines(IReadOnlyList<MarkingRecord> marking, IReadOnlyList<BriefSectionRecord> sections)
    {
        var groups = marking
            .GroupBy(record => (record.Type, record.MarksCorrect, record.MarksNegative, record.PartialPerOption))
            .ToList();
        var severalWays = groups.GroupBy(group => group.Key.Type).Where(lines => lines.Count() > 1).Select(lines => lines.Key).ToHashSet(StringComparer.Ordinal);

        return groups
            .Select(group => new MarkingLineDto
            {
                Type = group.Key.Type,
                Correct = group.Key.MarksCorrect,
                Wrong = group.Key.MarksNegative == 0 ? 0 : -group.Key.MarksNegative,
                PartialPerOption = group.Key.PartialPerOption,
                Sections = severalWays.Contains(group.Key.Type) ? NamesOf(group, sections) : null,
            })
            .OrderBy(line => OrderOf(line.Type))
            .ThenByDescending(line => line.Correct)
            .ThenBy(line => line.Wrong)
            .ToList();
    }

    /// <summary>The limit of "answer any N". Null when the section has no more than N questions, because then every answer counts.</summary>
    public static int? LimitOf(int? maxAttemptQuestions, int questionCount) =>
        maxAttemptQuestions is { } limit && limit > 0 && limit < questionCount ? limit : null;

    private static List<string> NamesOf(IEnumerable<MarkingRecord> records, IReadOnlyList<BriefSectionRecord> sections)
    {
        var used = records.Select(record => record.SectionId).ToHashSet();
        return sections.Where(section => used.Contains(section.Id)).OrderBy(section => section.DisplayOrder).Select(section => section.Name).ToList();
    }

    private static int OrderOf(string type)
    {
        var index = Array.IndexOf(TypeOrder, type);
        return index < 0 ? TypeOrder.Length : index;
    }
}

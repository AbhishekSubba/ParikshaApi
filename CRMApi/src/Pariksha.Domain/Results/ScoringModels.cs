using System.Text.Json;
using Pariksha.Domain.Content;

namespace Pariksha.Domain.Results;

/// <summary>
/// One question of a test as the scorer needs it: where it sits, how it is marked and what the answer is. Built
/// from <see cref="ResultKeyRow"/>. OptionKeys are the question's own letters in the author's order (the order
/// PaperShuffle shuffles); CorrectKeys is the subset that is right. Alternates are the other answers
/// the key accepts. MarksToAll is a dropped question: everyone gets its marks.
/// </summary>
public sealed record ScoringQuestion(
    Guid QuestionId,
    Guid SectionId,
    string SectionName,
    int SectionOrder,
    int DisplayOrder,
    int? MaxAttemptQuestions,
    string Type,
    decimal MarksCorrect,
    decimal MarksNegative,
    decimal MarksUnattempted,
    decimal? PartialPerOption,
    double? NumericAnswer,
    double? NumericTolerance,
    string Subject,
    string Topic,
    string Difficulty,
    Guid? PassageId,
    IReadOnlyList<string> OptionKeys,
    IReadOnlySet<string> CorrectKeys,
    IReadOnlyList<AlternateAnswer>? Alternates = null,
    bool MarksToAll = false)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static ScoringQuestion From(ResultKeyRow row)
    {
        var options = JsonSerializer.Deserialize<List<KeyOption>>(row.Options, Json) ?? [];

        return new ScoringQuestion(
            row.QuestionId,
            row.SectionId,
            row.SectionName,
            row.SectionOrder,
            row.DisplayOrder,
            row.MaxAttemptQuestions,
            row.Type,
            row.MarksCorrect,
            row.MarksNegative,
            row.MarksUnattempted,
            row.PartialPerOption,
            row.NumericAnswer,
            row.NumericTolerance,
            row.Subject,
            row.Topic,
            row.Difficulty,
            row.PassageId,
            options.Select(option => option.Key).ToList(),
            options.Where(option => option.Correct).Select(option => option.Key).ToHashSet(StringComparer.Ordinal),
            AlternateAnswers.Parse(row.AlternateAnswers),
            row.MarksToAll);
    }

    internal sealed record KeyOption(string Key, bool Correct);
}

/// <summary>What one question gave. SelectedKeys are the question's OWN letters, not the letters the student saw.</summary>
public sealed record QuestionScore(
    Guid QuestionId,
    Guid SectionId,
    string Outcome,
    decimal Marks,
    bool Counted,
    int TimeSeconds,
    IReadOnlyList<string> SelectedKeys,
    string NumericText);

public sealed record SectionScore(
    Guid SectionId,
    decimal Score,
    decimal MaxScore,
    int Correct,
    int Partial,
    int Wrong,
    int Skipped,
    int TimeSeconds);

/// <summary>The marks of one attempt, ready to be saved by fn_results_save.</summary>
public sealed record ScoreCard(
    decimal Score,
    decimal MaxScore,
    decimal MarksGained,
    decimal MarksLost,
    int TotalQuestions,
    int Attempted,
    int Correct,
    int Partial,
    int Wrong,
    int Skipped,
    decimal Accuracy,
    IReadOnlyList<SectionScore> Sections,
    IReadOnlyList<QuestionScore> Questions);

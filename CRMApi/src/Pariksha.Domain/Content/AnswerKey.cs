namespace Pariksha.Domain.Content;

/// <summary>
/// What decides how a question is marked: its type, its marks, its correct options and its numeric answer.
/// Once students have attempted a test that uses the question, this must not change, so old results stay true.
/// </summary>
public sealed record AnswerKey(
    string Type,
    decimal Marks,
    decimal Lost,
    double? NumericAnswer,
    double? NumericTolerance,
    IReadOnlyCollection<string> OptionKeys,
    IReadOnlyCollection<string> CorrectKeys)
{
    /// <summary>True when the two keys mark every answer the same way. The order of the keys does not matter.</summary>
    public bool SameAs(AnswerKey other) =>
        Type == other.Type
        && Marks == other.Marks
        && Lost == other.Lost
        && NumericAnswer == other.NumericAnswer
        && NumericTolerance == other.NumericTolerance
        && OptionKeys.Count == other.OptionKeys.Count
        && OptionKeys.ToHashSet(StringComparer.Ordinal).SetEquals(other.OptionKeys)
        && CorrectKeys.Count == other.CorrectKeys.Count
        && CorrectKeys.ToHashSet(StringComparer.Ordinal).SetEquals(other.CorrectKeys);
}

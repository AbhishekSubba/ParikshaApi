using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pariksha.Domain.Content;

/// <summary>
/// An answer accepted besides the main one, as some official keys do ("A or B"). Keys for a question with options, Value and
/// Tolerance for a numerical one. It is part of the answer key: it never goes to a student before the result is released.
/// </summary>
public sealed record AlternateAnswer(IReadOnlyList<string> Keys, double? Value = null, double Tolerance = 0)
{
    /// <summary>The same text for two answers that accept the same thing, whatever the order of the letters.</summary>
    public string Canonical => Value is { } value
        ? string.Create(CultureInfo.InvariantCulture, $"{value:R}±{Tolerance:R}")
        : string.Join(',', Keys.Order(StringComparer.Ordinal));
}

/// <summary>Reads and writes questions.alternate_answers: [{"keys":["A","C"]}] or [{"answer":0.5,"tolerance":0}].</summary>
public static class AlternateAnswers
{
    /// <summary>The database allows the same number.</summary>
    public const int Max = 5;

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static IReadOnlyList<AlternateAnswer> Parse(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? []
            : (JsonSerializer.Deserialize<List<Item>>(json, Json) ?? []).Select(item => new AlternateAnswer(item.Keys ?? [], item.Answer, item.Tolerance ?? 0)).ToList();

    public static string ToJson(IEnumerable<AlternateAnswer> answers) => JsonSerializer.Serialize(ToItems(answers), Json);

    /// <summary>The same shape as objects, for json that holds them inside something bigger.</summary>
    public static JsonElement ToElement(IEnumerable<AlternateAnswer> answers) => JsonSerializer.SerializeToElement(ToItems(answers), Json);

    public static bool Same(IReadOnlyCollection<AlternateAnswer>? left, IReadOnlyCollection<AlternateAnswer>? right) =>
        (left ?? []).Select(answer => answer.Canonical).ToHashSet(StringComparer.Ordinal).SetEquals((right ?? []).Select(answer => answer.Canonical));

    private static List<Item> ToItems(IEnumerable<AlternateAnswer> answers) =>
        answers
            .Select(answer => answer.Value is { } value
                ? new Item { Answer = value, Tolerance = answer.Tolerance }
                : new Item { Keys = answer.Keys.Order(StringComparer.Ordinal).ToList() })
            .ToList();

    internal sealed class Item
    {
        [JsonPropertyName("keys")]
        public List<string>? Keys { get; init; }

        [JsonPropertyName("answer")]
        public double? Answer { get; init; }

        [JsonPropertyName("tolerance")]
        public double? Tolerance { get; init; }
    }
}

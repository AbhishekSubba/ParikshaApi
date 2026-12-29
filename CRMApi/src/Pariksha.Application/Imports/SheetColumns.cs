namespace Pariksha.Application.Imports;

/// <summary>One column of a sheet: what the screens call it, and the names a header may use. Compared without case or punctuation.</summary>
internal sealed record SheetColumn(string Key, string Label, string[] Names, bool Required);

/// <summary>The parts of reading a sheet that every kind shares: finding the columns, reading a cell, skipping blank rows.</summary>
internal static class SheetColumns
{
    public static (Dictionary<string, int> Index, List<string> Missing) Find(IReadOnlyList<string> header, IReadOnlyList<SheetColumn> columns)
    {
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var missing = new List<string>();
        var normalised = header.Select(SheetVocabulary.Normal).ToList();

        foreach (var column in columns)
        {
            var found = normalised.FindIndex(cell => column.Names.Contains(cell, StringComparer.Ordinal));
            if (found >= 0)
            {
                index[column.Key] = found;
            }
            else if (column.Required)
            {
                missing.Add(column.Label);
            }
        }

        return (index, missing);
    }

    public static string Cell(IReadOnlyList<string> cells, IReadOnlyDictionary<string, int> index, string key) =>
        index.TryGetValue(key, out var at) && at < cells.Count ? (cells[at] ?? string.Empty).Trim() : string.Empty;

    public static bool IsBlank(IReadOnlyList<string> cells) => cells.All(cell => string.IsNullOrWhiteSpace(cell));
}

using System.Text;

namespace Pariksha.Application.Imports;

/// <summary>Reads and writes CSV as RFC 4180 describes it: quotes, doubled quotes and line breaks inside a cell.</summary>
public static class CsvFormat
{
    private static readonly char[] NeedsQuotes = [',', '"', '\r', '\n'];

    /// <summary>Splits CSV text into rows of cells. A byte order mark at the start is ignored.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> Parse(string text)
    {
        var rows = new List<IReadOnlyList<string>>();
        if (string.IsNullOrEmpty(text))
        {
            return rows;
        }

        if (text[0] == '﻿')
        {
            text = text[1..];
        }

        var row = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        var started = false;
        var i = 0;

        while (i < text.Length)
        {
            var c = text[i];

            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        cell.Append('"');
                        i += 2;
                        continue;
                    }

                    quoted = false;
                    i++;
                    continue;
                }

                cell.Append(c);
                i++;
                continue;
            }

            switch (c)
            {
                case '"' when cell.Length == 0:
                    quoted = true;
                    started = true;
                    i++;
                    break;
                case ',':
                    row.Add(cell.ToString());
                    cell.Clear();
                    started = true;
                    i++;
                    break;
                case '\r':
                case '\n':
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    i++;
                    row.Add(cell.ToString());
                    cell.Clear();
                    rows.Add(row);
                    row = [];
                    started = false;
                    break;
                default:
                    cell.Append(c);
                    started = true;
                    i++;
                    break;
            }
        }

        if (started || cell.Length > 0 || row.Count > 0)
        {
            row.Add(cell.ToString());
            rows.Add(row);
        }

        return rows;
    }

    /// <summary>Writes rows as CSV text with Windows line breaks, which Excel expects.</summary>
    public static string Write(IEnumerable<IReadOnlyList<string>> rows)
    {
        var builder = new StringBuilder();
        foreach (var row in rows)
        {
            for (var i = 0; i < row.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(',');
                }

                builder.Append(Quote(row[i]));
            }

            builder.Append("\r\n");
        }

        return builder.ToString();
    }

    private static string Quote(string value) =>
        value.IndexOfAny(NeedsQuotes) >= 0 ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : value;
}

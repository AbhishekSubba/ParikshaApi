using System.Globalization;
using ClosedXML.Excel;
using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Reports;

public sealed class ReportWorkbook : IReportWorkbook
{
    private const double MinWidth = 10;
    private const double MaxWidth = 48;

    /// <summary>Excel's limit for the name of a sheet.</summary>
    private const int MaxSheetNameLength = 31;

    public byte[] Write(string sheetName, IReadOnlyList<IReadOnlyList<string>> rows, IReadOnlyCollection<string> numberColumns)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(SafeSheetName(sheetName));

        IReadOnlyList<string> header = rows.Count > 0 ? rows[0] : Array.Empty<string>();
        var isNumber = header.Select(name => numberColumns.Contains(name, StringComparer.Ordinal)).ToArray();
        var widths = header.Select(name => (double)name.Length).ToArray();

        for (var row = 0; row < rows.Count; row++)
        {
            var cells = rows[row];
            for (var column = 0; column < cells.Count; column++)
            {
                var cell = sheet.Cell(row + 1, column + 1);
                var text = cells[column] ?? string.Empty;

                if (row > 0 && column < isNumber.Length && isNumber[column])
                {
                    if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
                    {
                        cell.Value = (double)number;
                        cell.Style.NumberFormat.Format = number == decimal.Truncate(number) && !text.Contains('.', StringComparison.Ordinal) ? "#,##0" : "#,##0.00";
                    }
                }
                else if (text.Length > 0)
                {
                    // Always text: a value is never read as a formula, a date or a number, so "=SUM(A1)" and "007" stay as written.
                    cell.SetValue(text);
                    cell.Style.NumberFormat.Format = "@";
                }

                if (column < widths.Length)
                {
                    widths[column] = Math.Max(widths[column], Math.Min(text.Length, MaxWidth));
                }
            }
        }

        for (var column = 0; column < widths.Length; column++)
        {
            sheet.Column(column + 1).Width = Math.Clamp(widths[column] + 2, MinWidth, MaxWidth);
        }

        if (rows.Count > 0 && header.Count > 0)
        {
            var headerRow = sheet.Row(1);
            headerRow.Style.Font.Bold = true;
            headerRow.Style.Fill.BackgroundColor = XLColor.LightGray;
            sheet.SheetView.FreezeRows(1);

            for (var column = 0; column < isNumber.Length; column++)
            {
                if (isNumber[column])
                {
                    sheet.Cell(1, column + 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                }
            }

            if (rows.Count > 1)
            {
                sheet.Range(1, 1, rows.Count, header.Count).SetAutoFilter();
            }
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    /// <summary>Excel refuses names longer than 31 characters and these characters: \ / ? * [ ] :</summary>
    internal static string SafeSheetName(string? name)
    {
        var cleaned = new string((name ?? string.Empty).Where(c => c is not ('\\' or '/' or '?' or '*' or '[' or ']' or ':')).ToArray()).Trim();
        if (cleaned.Length == 0)
        {
            return "Report";
        }

        return cleaned.Length > MaxSheetNameLength ? cleaned[..MaxSheetNameLength] : cleaned;
    }
}

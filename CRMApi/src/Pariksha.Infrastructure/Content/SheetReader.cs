using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Imports;
using Pariksha.Domain.Content;

namespace Pariksha.Infrastructure.Content;

/// <summary>Reads the first sheet of an .xlsx file, or a .csv file. Every cell becomes trimmed text.</summary>
public sealed class SheetReader : ISheetReader
{
    /// <summary>Rows and columns far beyond what a real sheet has. They stop a sheet with one stray cell at row 1,000,000 from using all the memory.</summary>
    private const int MaxScannedRows = ImportLimits.MaxRows * 4;
    private const int MaxScannedColumns = 60;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    static SheetReader()
    {
        // Windows-1252 is what Excel writes a CSV in on an Indian Windows PC. It is not built in on .NET Core.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public Task<Result<SheetData>> ReadAsync(string fileName, byte[] content, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();

        var result = extension switch
        {
            ".csv" => ReadCsv(content),
            ".xlsx" => ReadXlsx(content, cancellationToken),
            _ => Result<SheetData>.Failure(Errors.FileTypeNotSupported),
        };

        return Task.FromResult(result);
    }

    private static Result<SheetData> ReadCsv(byte[] content)
    {
        string text;
        try
        {
            text = StrictUtf8.GetString(content);
        }
        catch (DecoderFallbackException)
        {
            text = Encoding.GetEncoding(1252).GetString(content);
        }

        var rows = CsvFormat.Parse(text)
            .Select(row => (IReadOnlyList<string>)row.Select(cell => cell.Trim()).ToList())
            .ToList();

        return new SheetData("CSV file", rows);
    }

    private static Result<SheetData> ReadXlsx(byte[] content, CancellationToken cancellationToken)
    {
        // An .xlsx file is a zip archive, and every zip starts with these two letters.
        if (content.Length < 4 || content[0] != (byte)'P' || content[1] != (byte)'K')
        {
            return Errors.ImportFileUnreadable;
        }

        try
        {
            using var stream = new MemoryStream(content, writable: false);
            using var workbook = new XLWorkbook(stream);

            var sheet = workbook.Worksheets.FirstOrDefault(item => item.Visibility == XLWorksheetVisibility.Visible)
                ?? workbook.Worksheets.FirstOrDefault();
            if (sheet is null)
            {
                return Errors.ImportEmpty;
            }

            var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
            var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
            if (lastRow == 0 || lastColumn == 0)
            {
                return Errors.ImportEmpty;
            }

            if (lastRow > MaxScannedRows)
            {
                return Errors.ImportTooManyRows(ImportLimits.MaxRows);
            }

            lastColumn = Math.Min(lastColumn, MaxScannedColumns);

            // Every row from 1 to the last is kept, empty ones too, so a row number in a report is the number Excel shows.
            var rows = new List<IReadOnlyList<string>>(lastRow);
            for (var rowNumber = 1; rowNumber <= lastRow; rowNumber++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var cells = new string[lastColumn];
                for (var column = 1; column <= lastColumn; column++)
                {
                    cells[column - 1] = CellText(sheet.Cell(rowNumber, column));
                }

                rows.Add(cells);
            }

            return new SheetData(sheet.Name, rows);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A damaged file, a password-protected one, or something that is not Excel under an .xlsx name.
            return Errors.ImportFileUnreadable;
        }
    }

    private static string CellText(IXLCell cell)
    {
        if (cell.IsEmpty())
        {
            return string.Empty;
        }

        var value = cell.Value;

        if (value.IsText)
        {
            return value.GetText().Trim();
        }

        if (value.IsNumber)
        {
            // "R" keeps every digit and never uses a comma for decimals, whatever the server's language is.
            return value.GetNumber().ToString("R", CultureInfo.InvariantCulture);
        }

        if (value.IsDateTime)
        {
            return value.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (value.IsBoolean)
        {
            return value.GetBoolean() ? "TRUE" : "FALSE";
        }

        return string.Empty;
    }
}

using ClosedXML.Excel;
using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Content;

public sealed class WorkbookWriter : IWorkbookWriter
{
    public byte[] WriteTable(string sheetName, IReadOnlyList<IReadOnlyList<string>> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName);

        // Text format on every cell, so Excel keeps "7" and "0.50" exactly as they were written.
        sheet.Style.NumberFormat.Format = "@";
        sheet.Style.Alignment.WrapText = true;
        sheet.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
        sheet.ColumnWidth = 26;

        for (var row = 0; row < rows.Count; row++)
        {
            var cells = rows[row];
            for (var column = 0; column < cells.Count; column++)
            {
                sheet.Cell(row + 1, column + 1).Value = cells[column];
            }
        }

        if (rows.Count > 0)
        {
            var header = sheet.Row(1);
            header.Style.Font.Bold = true;
            header.Style.Fill.BackgroundColor = XLColor.LightGray;
            sheet.SheetView.FreezeRows(1);
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}

using Pariksha.Application.Dtos;

namespace Pariksha.Application.Abstractions;

/// <summary>Draws a receipt, tax invoice or credit note as a one-page PDF.</summary>
public interface IReceiptPdfRenderer
{
    byte[] Render(ReceiptDto receipt);
}

/// <summary>Writes a report as an Excel file.</summary>
public interface IReportWorkbook
{
    /// <summary>
    /// The first row is the header. A column whose header is in <paramref name="numberColumns"/> is written as numbers (an empty cell stays
    /// empty); every other cell is text, so Excel never changes what it holds and never treats it as a formula.
    /// </summary>
    byte[] Write(string sheetName, IReadOnlyList<IReadOnlyList<string>> rows, IReadOnlyCollection<string> numberColumns);
}

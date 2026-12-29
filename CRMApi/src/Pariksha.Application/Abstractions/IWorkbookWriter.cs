namespace Pariksha.Application.Abstractions;

/// <summary>Writes a table as an Excel file. Templates and error reports use it.</summary>
public interface IWorkbookWriter
{
    /// <summary>The first row is the header. Every cell is written as text, so Excel does not change what it holds.</summary>
    byte[] WriteTable(string sheetName, IReadOnlyList<IReadOnlyList<string>> rows);
}

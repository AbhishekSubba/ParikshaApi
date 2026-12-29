using Pariksha.Application.Common;

namespace Pariksha.Application.Abstractions;

/// <summary>The first sheet of a file. The first row is the header and every cell is trimmed text.</summary>
public sealed record SheetData(string SheetName, IReadOnlyList<IReadOnlyList<string>> Rows);

public interface ISheetReader
{
    /// <summary>
    /// Reads an .xlsx or .csv file. Fails with FILE_TYPE_NOT_SUPPORTED for another extension and with
    /// IMPORT_FILE_UNREADABLE when the file is damaged.
    /// </summary>
    Task<Result<SheetData>> ReadAsync(string fileName, byte[] content, CancellationToken cancellationToken);
}

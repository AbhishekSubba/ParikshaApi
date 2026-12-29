namespace Pariksha.Application.Dtos;

/// <summary>One problem in a sheet. The same shape as the React app's ImportRowError.</summary>
public sealed record ImportRowErrorDto
{
    /// <summary>The row number in the sheet, counting the header as row 1.</summary>
    public int Row { get; init; }
    public string Column { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string Fix { get; init; } = string.Empty;
}

/// <summary>What the server found in an uploaded sheet, before anything is saved. The same shape as the React app's ImportPreview.</summary>
public sealed record ImportPreviewDto
{
    public Guid ImportId { get; init; }
    public string Kind { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public string SheetName { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public int TotalRows { get; init; }
    public int ValidRows { get; init; }
    public int ErrorRows { get; init; }
    public int DuplicateRows { get; init; }
    public IReadOnlyList<ImportRowErrorDto> Errors { get; init; } = [];

    /// <summary>True when the sheet has more problems than are listed. The row counts above are still exact.</summary>
    public bool ErrorsTruncated { get; init; }
}

public sealed record ImportResultDto
{
    public int Imported { get; init; }
    public int Skipped { get; init; }
}

/// <summary>A file to send back: the error report or a template.</summary>
public sealed record DownloadFile(byte[] Content, string ContentType, string FileName);

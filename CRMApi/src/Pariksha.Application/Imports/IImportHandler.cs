using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Imports;

public sealed record ImportContext(Guid TenantId, Guid UserId);

/// <summary>What was found in a sheet. Valid rows are the ones that would be saved.</summary>
public sealed record ImportCheck(
    int TotalRows,
    int ValidRows,
    int ErrorRows,
    int DuplicateRows,
    IReadOnlyList<ImportErrorRecord> Errors);

public sealed record ImportSaved(int Imported, int Skipped);

/// <summary>
/// One kind of sheet: questions today, students and leads later. The import service does the parts that are
/// the same for every kind (size, file type, storing the preview, confirming, the error report) and asks the
/// handler for the parts that differ. A new kind is a new handler that is registered with the container.
/// </summary>
public interface IImportHandler
{
    /// <summary>One of <see cref="ImportKinds"/>.</summary>
    string Kind { get; }

    /// <summary>The permission a person needs to import this kind.</summary>
    string RequiredPermission { get; }

    /// <summary>The header row followed by sample rows.</summary>
    IReadOnlyList<IReadOnlyList<string>> Template { get; }

    /// <summary>The file name of the template, without its extension.</summary>
    string TemplateName { get; }

    /// <summary>Checks every row. Nothing is saved.</summary>
    Task<Result<ImportCheck>> CheckAsync(ImportContext context, SheetData sheet, CancellationToken cancellationToken);

    /// <summary>Checks the rows again and saves the valid ones, all together or not at all.</summary>
    Task<Result<ImportSaved>> CommitAsync(ImportContext context, Guid jobId, SheetData sheet, CancellationToken cancellationToken);
}

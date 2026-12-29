using System.Text;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Imports;
using Pariksha.Application.Mapping;
using Pariksha.Domain.Content;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Services;

public sealed class ImportService : IImportService
{
    public const string CsvType = "text/csv; charset=utf-8";
    public const string XlsxType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private const int MaxFileNameLength = 200;

    private readonly IReadOnlyDictionary<string, IImportHandler> _handlers;
    private readonly IImportRepository _imports;
    private readonly ISheetReader _reader;
    private readonly IWorkbookWriter _writer;
    private readonly ICurrentUser _currentUser;

    public ImportService(
        IEnumerable<IImportHandler> handlers,
        IImportRepository imports,
        ISheetReader reader,
        IWorkbookWriter writer,
        ICurrentUser currentUser)
    {
        _handlers = handlers.ToDictionary(handler => handler.Kind, StringComparer.Ordinal);
        _imports = imports;
        _reader = reader;
        _writer = writer;
        _currentUser = currentUser;
    }

    public async Task<Result<ImportPreviewDto>> UploadAsync(string kind, string fileName, byte[] content, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        var handler = FindHandler(kind);
        if (handler.IsFailure)
        {
            return handler.Error;
        }

        if (!RolePermissions.Has(_currentUser.Role, handler.Value.RequiredPermission))
        {
            return Errors.Forbidden;
        }

        if (content.LongLength > ImportLimits.MaxFileBytes)
        {
            return Errors.FileTooLarge(ImportLimits.MaxFileMegabytes);
        }

        var sheet = await _reader.ReadAsync(fileName, content, cancellationToken);
        if (sheet.IsFailure)
        {
            return sheet.Error;
        }

        var context = new ImportContext(tenantId, userId);
        var check = await handler.Value.CheckAsync(context, sheet.Value, cancellationToken);
        if (check.IsFailure)
        {
            return check.Error;
        }

        var found = check.Value;
        var stored = found.Errors.Take(ImportLimits.MaxStoredErrors).ToList();
        var truncated = found.Errors.Count > stored.Count;
        var importId = Guid.CreateVersion7();
        var name = CleanFileName(fileName);

        await _imports.CreateAsync(
            tenantId,
            userId,
            new NewImportJob(
                importId,
                handler.Value.Kind,
                name,
                sheet.Value.SheetName,
                content.LongLength,
                content,
                found.TotalRows,
                found.ValidRows,
                found.ErrorRows,
                found.DuplicateRows,
                truncated,
                stored),
            cancellationToken);

        return new ImportPreviewDto
        {
            ImportId = importId,
            Kind = handler.Value.Kind,
            FileName = name,
            SheetName = sheet.Value.SheetName,
            SizeBytes = content.LongLength,
            TotalRows = found.TotalRows,
            ValidRows = found.ValidRows,
            ErrorRows = found.ErrorRows,
            DuplicateRows = found.DuplicateRows,
            Errors = stored.Select(error => error.ToDto()).ToList(),
            ErrorsTruncated = truncated,
        };
    }

    public async Task<Result<ImportResultDto>> ConfirmAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        var job = await _imports.GetAsync(tenantId, userId, id, cancellationToken);
        if (job is null || job.Status != ImportStatuses.Previewed)
        {
            return Errors.ImportExpired;
        }

        var handler = FindHandler(job.Kind);
        if (handler.IsFailure)
        {
            return handler.Error;
        }

        // The permission is checked again here, because the person's role may have changed since the upload.
        if (!RolePermissions.Has(_currentUser.Role, handler.Value.RequiredPermission))
        {
            return Errors.Forbidden;
        }

        // Taking the sheet moves the job to "processing" in one step, so a second click finds nothing to take.
        var claimed = await _imports.ClaimAsync(tenantId, userId, id, cancellationToken);
        if (claimed is null)
        {
            return Errors.ImportExpired;
        }

        try
        {
            var sheet = await _reader.ReadAsync(claimed.FileName, claimed.FileContent, cancellationToken);
            if (sheet.IsFailure)
            {
                await _imports.FailAsync(tenantId, id, CancellationToken.None);
                return sheet.Error;
            }

            var saved = await handler.Value.CommitAsync(new ImportContext(tenantId, userId), id, sheet.Value, cancellationToken);
            if (saved.IsFailure)
            {
                await _imports.FailAsync(tenantId, id, CancellationToken.None);
                return saved.Error;
            }

            return new ImportResultDto { Imported = saved.Value.Imported, Skipped = saved.Value.Skipped };
        }
        catch
        {
            // The rows were saved in one transaction, so nothing was saved. Close the job so it does not stay "processing".
            await _imports.FailAsync(tenantId, id, CancellationToken.None);
            throw;
        }
    }

    public async Task<Result> CancelAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        await _imports.CancelAsync(tenantId, userId, id, cancellationToken);
        return Result.Success();
    }

    public async Task<Result<DownloadFile>> GetErrorReportAsync(Guid id, string format, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        if (!IsFormat(format))
        {
            return Errors.ValidationField("format", "Choose csv or xlsx.");
        }

        var job = await _imports.GetAsync(tenantId, userId, id, cancellationToken);
        if (job is null)
        {
            return Errors.ImportExpired;
        }

        var problems = await _imports.GetErrorsAsync(tenantId, userId, id, cancellationToken);

        var rows = new List<IReadOnlyList<string>> { new[] { "Row", "Column", "Problem", "How to fix" } };
        rows.AddRange(problems.Select(problem => (IReadOnlyList<string>)new[]
        {
            problem.RowNumber.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Safe(problem.ColumnName),
            Safe(problem.Message),
            Safe(problem.Fix),
        }));

        if (job.ErrorsTruncated)
        {
            rows.Add(new[] { string.Empty, string.Empty, $"Only the first {ImportLimits.MaxStoredErrors:N0} problems are listed.", "Fix these and upload the sheet again to see the rest." });
        }

        var baseName = Path.GetFileNameWithoutExtension(job.FileName);
        return ToFile(rows, "Problems", $"{(baseName.Length > 0 ? baseName : "import")}-problems", format);
    }

    public Task<Result<DownloadFile>> GetTemplateAsync(string kind, string format, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is null)
        {
            return Task.FromResult<Result<DownloadFile>>(Errors.TenantRequired);
        }

        if (!IsFormat(format))
        {
            return Task.FromResult<Result<DownloadFile>>(Errors.ValidationField("format", "Choose csv or xlsx."));
        }

        var handler = FindHandler(kind);
        if (handler.IsFailure)
        {
            return Task.FromResult<Result<DownloadFile>>(handler.Error);
        }

        if (!RolePermissions.Has(_currentUser.Role, handler.Value.RequiredPermission))
        {
            return Task.FromResult<Result<DownloadFile>>(Errors.Forbidden);
        }

        return Task.FromResult(ToFile(handler.Value.Template, "Template", handler.Value.TemplateName, format));
    }

    private Result<IImportHandler> FindHandler(string kind)
    {
        if (!ImportKinds.IsValid(kind))
        {
            return Errors.ValidationField("kind", "Choose what you are importing: questions, students or leads.");
        }

        if (!_handlers.TryGetValue(kind, out var handler))
        {
            return Errors.ImportKindNotSupported;
        }

        return Result<IImportHandler>.Success(handler);
    }

    private Result<DownloadFile> ToFile(IReadOnlyList<IReadOnlyList<string>> rows, string sheetName, string baseName, string format)
    {
        if (format == "xlsx")
        {
            return new DownloadFile(_writer.WriteTable(sheetName, rows), XlsxType, $"{baseName}.xlsx");
        }

        // The byte order mark makes Excel read the file as UTF-8, so rupee signs and Hindi letters survive.
        var text = Encoding.UTF8.GetBytes(CsvFormat.Write(rows));
        var content = Encoding.UTF8.GetPreamble().Concat(text).ToArray();
        return new DownloadFile(content, CsvType, $"{baseName}.csv");
    }

    private static bool IsFormat(string format) => format is "csv" or "xlsx";

    /// <summary>
    /// A cell that starts with = + - or @ is read as a formula by Excel. The messages are ours, but they can
    /// quote what the person typed, so they get a leading apostrophe, the usual guard.
    /// </summary>
    private static string Safe(string text) =>
        text.Length > 0 && text[0] is '=' or '+' or '-' or '@' ? "'" + text : text;

    private static string CleanFileName(string fileName)
    {
        var name = Path.GetFileName(fileName ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            name = "sheet";
        }

        return name.Length > MaxFileNameLength ? name[..MaxFileNameLength] : name;
    }
}

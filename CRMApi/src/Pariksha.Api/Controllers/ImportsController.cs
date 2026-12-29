using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Content;

namespace Pariksha.Api.Controllers;

/// <summary>
/// Importing from a spreadsheet, in two steps: upload checks the sheet and saves nothing, confirm saves it.
/// The same routes as the React app's adminImport.api.ts. What each kind of sheet needs is decided by the
/// service, so this controller only asks that the person is signed in.
/// </summary>
[Route("api/v1/admin/imports")]
[Authorize]
public sealed class ImportsController : ApiControllerBase
{
    /// <summary>A little more than the 10 MB file limit, for the form fields around the file.</summary>
    private const int MaxRequestBytes = 12 * 1024 * 1024;

    private readonly IImportService _imports;

    public ImportsController(IImportService imports)
    {
        _imports = imports;
    }

    /// <summary>Checks an uploaded .xlsx or .csv file. Send multipart/form-data with the fields kind and file.</summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [EnableRateLimiting(RateLimitPolicies.Import)]
    public async Task<IActionResult> Upload([FromForm] string? kind, IFormFile? file, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(kind))
        {
            return Fail(Errors.ValidationField("kind", "Choose what you are importing: questions, students or leads."));
        }

        if (file is null || file.Length == 0)
        {
            return Fail(Errors.ValidationField("file", "Choose a file to upload."));
        }

        if (file.Length > ImportLimits.MaxFileBytes)
        {
            return Fail(Errors.FileTooLarge(ImportLimits.MaxFileMegabytes));
        }

        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream((int)file.Length);
        await stream.CopyToAsync(buffer, cancellationToken);

        return Respond(await _imports.UploadAsync(kind.Trim(), file.FileName, buffer.ToArray(), cancellationToken));
    }

    /// <summary>Saves the rows that passed the check. The sheet is checked again as it is saved.</summary>
    [HttpPost("{id:guid}/confirm")]
    public async Task<IActionResult> Confirm(Guid id, CancellationToken cancellationToken) =>
        Respond(await _imports.ConfirmAsync(id, cancellationToken));

    /// <summary>Throws the upload away. Succeeds even when it is already gone.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken) =>
        RespondNoContent(await _imports.CancelAsync(id, cancellationToken));

    /// <summary>The problems found, as a file the person can open in Excel next to their sheet. csv (the default) or xlsx.</summary>
    [HttpGet("{id:guid}/errors")]
    public async Task<IActionResult> ErrorReport(Guid id, [FromQuery] string? format, CancellationToken cancellationToken) =>
        RespondFile(await _imports.GetErrorReportAsync(id, format ?? "csv", cancellationToken));

    /// <summary>A sheet with the column names and two sample rows. csv (the default) or xlsx.</summary>
    [HttpGet("template")]
    public async Task<IActionResult> Template([FromQuery] string? kind, [FromQuery] string? format, CancellationToken cancellationToken) =>
        RespondFile(await _imports.GetTemplateAsync(kind ?? ImportKinds.Questions, format ?? "csv", cancellationToken));

    private IActionResult RespondFile(Result<DownloadFile> result) =>
        result.IsSuccess
            ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName)
            : Fail(result.Error);
}

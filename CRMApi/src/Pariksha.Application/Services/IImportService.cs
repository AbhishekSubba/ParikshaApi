using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>
/// Importing from a sheet takes two steps, as in the React app. Upload checks the whole sheet and saves nothing,
/// and Confirm saves the rows that passed. The person sees the problems between the two steps.
/// </summary>
public interface IImportService
{
    /// <param name="kind">questions, students or leads. Only questions can be imported so far.</param>
    Task<Result<ImportPreviewDto>> UploadAsync(string kind, string fileName, byte[] content, CancellationToken cancellationToken);

    /// <summary>Saves the rows that passed. Fails with IMPORT_EXPIRED when the upload is unknown, used or more than a day old.</summary>
    Task<Result<ImportResultDto>> ConfirmAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Throws the upload away. It is not an error when it is already gone.</summary>
    Task<Result> CancelAsync(Guid id, CancellationToken cancellationToken);

    /// <param name="format">csv or xlsx.</param>
    Task<Result<DownloadFile>> GetErrorReportAsync(Guid id, string format, CancellationToken cancellationToken);

    /// <param name="format">csv or xlsx.</param>
    Task<Result<DownloadFile>> GetTemplateAsync(string kind, string format, CancellationToken cancellationToken);
}

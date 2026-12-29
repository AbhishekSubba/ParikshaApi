using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>Excel reports for the people who run the institute, and PDF receipts for them and for students.</summary>
public interface IReportService
{
    /// <summary>The reports the signed-in person's role may run.</summary>
    Result<IReadOnlyList<ReportInfoDto>> List();

    /// <summary>Builds one report as an Excel file. It uses the same data, filters and permissions as the screen it belongs to.</summary>
    Task<Result<GeneratedFile>> BuildAsync(string type, ReportQuery query, CancellationToken cancellationToken);

    /// <summary>A receipt, tax invoice or credit note of the institute, as a PDF. Needs the permission to see revenue.</summary>
    Task<Result<GeneratedFile>> GetReceiptPdfAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>One of the student's own receipts, as a PDF.</summary>
    Task<Result<GeneratedFile>> GetMyReceiptPdfAsync(Guid id, CancellationToken cancellationToken);
}

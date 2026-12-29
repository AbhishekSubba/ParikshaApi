using System.Globalization;
using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Imports;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Reports;
using Rows = System.Collections.Generic.IReadOnlyList<System.Collections.Generic.IReadOnlyList<string>>;

namespace Pariksha.Application.Services;

public sealed class ReportService : IReportService
{
    /// <summary>The most data rows in one report. An institute with more should choose a batch or a period.</summary>
    public const int MaxRows = 50_000;

    private readonly IStudentAdminService _students;
    private readonly IFeeService _fees;
    private readonly IAccountingService _accounting;
    private readonly ILeadService _leads;
    private readonly IPaymentService _payments;
    private readonly IReceiptPdfRenderer _pdf;
    private readonly IReportWorkbook _workbook;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<ReportQuery> _queryValidator;

    public ReportService(
        IStudentAdminService students,
        IFeeService fees,
        IAccountingService accounting,
        ILeadService leads,
        IPaymentService payments,
        IReceiptPdfRenderer pdf,
        IReportWorkbook workbook,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<ReportQuery> queryValidator)
    {
        _students = students;
        _fees = fees;
        _accounting = accounting;
        _leads = leads;
        _payments = payments;
        _pdf = pdf;
        _workbook = workbook;
        _currentUser = currentUser;
        _clock = clock;
        _queryValidator = queryValidator;
    }

    public Result<IReadOnlyList<ReportInfoDto>> List()
    {
        if (_currentUser.TenantId is null)
        {
            return Errors.TenantRequired;
        }

        IReadOnlyList<ReportInfoDto> reports = ReportCatalog.For(_currentUser.Role)
            .Select(report => new ReportInfoDto
            {
                Type = report.Type,
                Title = report.Title,
                Description = report.Description,
                Filters = report.Filters,
            })
            .ToList();
        return Result<IReadOnlyList<ReportInfoDto>>.Success(reports);
    }

    public async Task<Result<GeneratedFile>> BuildAsync(string type, ReportQuery query, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is null)
        {
            return Errors.TenantRequired;
        }

        var definition = ReportCatalog.Find(type);
        if (definition is null)
        {
            return Errors.ReportNotFound;
        }

        // The reports share one address, so the permission each one needs is checked here and not by an attribute.
        if (!RolePermissions.Has(_currentUser.Role, definition.Permission))
        {
            return Errors.Forbidden;
        }

        query ??= new ReportQuery();
        if (await _queryValidator.CheckAsync(query, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        var status = string.IsNullOrWhiteSpace(query.Status) ? null : query.Status.Trim();

        Result<Rows> table = definition.Type switch
        {
            ReportCatalog.Students => await FromCsvAsync(_students.ExportAsync(
                new StudentQuery { BatchId = query.BatchId, Status = status, Search = search }, cancellationToken)),
            ReportCatalog.FeeDues => await FromCsvAsync(_fees.ExportAsync(
                new FeeQuery { BatchId = query.BatchId, Status = status, Search = search }, cancellationToken)),
            ReportCatalog.Payments => await FromCsvAsync(_accounting.ExportLedgerAsync(
                new LedgerQuery { From = query.From, To = query.To, Status = status, Search = search }, cancellationToken)),
            ReportCatalog.GstSummary => await GstTableAsync(query, cancellationToken),
            ReportCatalog.Leads => await LeadsTableAsync(search, cancellationToken),
            _ => Errors.ReportNotFound,
        };

        if (table.IsFailure)
        {
            return table.Error;
        }

        if (table.Value.Count - 1 > MaxRows)
        {
            return Errors.ReportTooLarge(MaxRows);
        }

        var bytes = _workbook.Write(definition.Title, table.Value, definition.NumberColumns);
        var day = IndiaTime.Today(_clock.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new GeneratedFile($"{definition.Type}-{day}.xlsx", GeneratedFile.ExcelType, bytes);
    }

    public async Task<Result<GeneratedFile>> GetReceiptPdfAsync(Guid id, CancellationToken cancellationToken)
    {
        var receipt = await _accounting.GetReceiptAsync(id, cancellationToken);
        return receipt.IsFailure ? receipt.Error : ToPdf(receipt.Value);
    }

    public async Task<Result<GeneratedFile>> GetMyReceiptPdfAsync(Guid id, CancellationToken cancellationToken)
    {
        var receipt = await _payments.GetMyReceiptAsync(id, cancellationToken);
        return receipt.IsFailure ? receipt.Error : ToPdf(receipt.Value);
    }

    // ------------------------------------------------------------------ Helpers

    private GeneratedFile ToPdf(ReceiptDto receipt) =>
        new(DocumentFormat.FileName(receipt.Number, "receipt") + ".pdf", GeneratedFile.PdfType, _pdf.Render(receipt));

    /// <summary>Reports that already exist as a CSV export are read back from it, so a report and its export can never disagree.</summary>
    private static async Task<Result<Rows>> FromCsvAsync(Task<Result<string>> export)
    {
        var csv = await export;
        if (csv.IsFailure)
        {
            return csv.Error;
        }

        Rows rows = CsvFormat.Parse(csv.Value);
        return Result<Rows>.Success(rows);
    }

    private async Task<Result<Rows>> GstTableAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var summary = await _accounting.GstSummaryAsync(query.From, query.To, cancellationToken);
        if (summary.IsFailure)
        {
            return summary.Error;
        }

        var rows = new List<IReadOnlyList<string>>
        {
            new[] { "Month", "Document type", "Documents", "Taxable value", "CGST", "SGST", "IGST", "Total" },
        };
        rows.AddRange(summary.Value.Rows.Select(row => (IReadOnlyList<string>)new[]
        {
            row.Month,
            row.DocType,
            row.Documents.ToString(CultureInfo.InvariantCulture),
            Money(row.Taxable),
            Money(row.Cgst),
            Money(row.Sgst),
            Money(row.Igst),
            Money(row.Total),
        }));
        return Result<Rows>.Success(rows);
    }

    private async Task<Result<Rows>> LeadsTableAsync(string? search, CancellationToken cancellationToken)
    {
        var leads = await _leads.ListAsync(new LeadQuery { Search = search }, cancellationToken);
        if (leads.IsFailure)
        {
            return leads.Error;
        }

        var rows = new List<IReadOnlyList<string>>
        {
            new[]
            {
                "Name", "Phone", "Exam", "Programme", "Target year", "Level", "Source", "Stage", "Payable fee", "Counsellor",
                "Next follow-up", "Created", "Lost reason",
            },
        };
        rows.AddRange(leads.Value.Items.Select(lead => (IReadOnlyList<string>)new[]
        {
            lead.Name,
            lead.PhoneMasked,
            lead.Exam,
            lead.Interest.ProgramId,
            lead.Interest.TargetYear?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            lead.Interest.Level,
            lead.Source,
            lead.Stage,
            Money(lead.Payable),
            lead.CounsellorName,
            lead.NextFollowUpAt is { } next ? IndiaClock(next) : string.Empty,
            IndiaClock(lead.CreatedAt),
            lead.LostReason ?? string.Empty,
        }));
        return Result<Rows>.Success(rows);
    }

    private static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>"2026-12-05 15:00", the time in India.</summary>
    private static string IndiaClock(DateTimeOffset time) =>
        time.ToOffset(IndiaTime.Offset).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}

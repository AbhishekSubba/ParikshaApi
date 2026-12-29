using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>Excel reports. Each one needs the same permission as the screen it comes from; the service checks it.</summary>
[Route("api/v1/admin/reports")]
[Authorize(Roles = Roles.StaffList)]
public sealed class AdminReportsController : ApiControllerBase
{
    private readonly IReportService _reports;

    public AdminReportsController(IReportService reports)
    {
        _reports = reports;
    }

    /// <summary>The reports the signed-in person may download.</summary>
    [HttpGet]
    public IActionResult List() => Respond(_reports.List());

    /// <summary>One report as an Excel file: students, leads, fee-dues, payments or gst-summary.</summary>
    [HttpGet("{type}")]
    [EnableRateLimiting(RateLimitPolicies.Reports)]
    public async Task<IActionResult> Download(string type, [FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
        RespondFile(await _reports.BuildAsync(type, query, cancellationToken));
}

/// <summary>A receipt, tax invoice or credit note as a PDF, for the accounts team.</summary>
[Route("api/v1/crm/receipts")]
public sealed class CrmReceiptPdfController : ApiControllerBase
{
    private readonly IReportService _reports;

    public CrmReceiptPdfController(IReportService reports)
    {
        _reports = reports;
    }

    [HttpGet("{id:guid}/pdf")]
    [Authorize(Policy = Permissions.SeeRevenue)]
    [EnableRateLimiting(RateLimitPolicies.Reports)]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken) =>
        RespondFile(await _reports.GetReceiptPdfAsync(id, cancellationToken));
}

/// <summary>A student's own receipt as a PDF.</summary>
[Route("api/v1/me/receipts")]
[Authorize(Roles = Roles.Student)]
public sealed class MeReceiptPdfController : ApiControllerBase
{
    private readonly IReportService _reports;

    public MeReceiptPdfController(IReportService reports)
    {
        _reports = reports;
    }

    [HttpGet("{id:guid}/pdf")]
    [EnableRateLimiting(RateLimitPolicies.Reports)]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken) =>
        RespondFile(await _reports.GetMyReceiptPdfAsync(id, cancellationToken));
}

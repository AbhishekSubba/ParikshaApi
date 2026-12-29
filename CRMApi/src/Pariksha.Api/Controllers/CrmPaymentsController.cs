using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>The accountant's view: every payment, receipts, the GST numbers, refunds, and the institute's Razorpay keys.</summary>
[Route("api/v1/crm")]
public sealed class CrmPaymentsController : ApiControllerBase
{
    private readonly IAccountingService _accounting;
    private readonly IPaymentSettingsService _settings;

    public CrmPaymentsController(IAccountingService accounting, IPaymentSettingsService settings)
    {
        _accounting = accounting;
        _settings = settings;
    }

    /// <summary>Every payment in a period, online and written down at the desk, with its tax split.</summary>
    [HttpGet("payments")]
    [Authorize(Policy = Permissions.SeeRevenue)]
    public async Task<IActionResult> Ledger([FromQuery] LedgerQuery query, CancellationToken cancellationToken) =>
        Respond(await _accounting.LedgerAsync(query, cancellationToken));

    /// <summary>The ledger as CSV, for the accountant. Every payment that matches, not only one page.</summary>
    [HttpGet("payments/export")]
    [Authorize(Policy = Permissions.SeeRevenue)]
    public async Task<IActionResult> ExportLedger([FromQuery] LedgerQuery query, CancellationToken cancellationToken) =>
        RespondCsv(await _accounting.ExportLedgerAsync(query, cancellationToken), "payments.csv");

    /// <summary>Taxable value and tax by month and document type. The financial year so far when no dates are sent.</summary>
    [HttpGet("payments/gst-summary")]
    [Authorize(Policy = Permissions.SeeRevenue)]
    public async Task<IActionResult> GstSummary([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken) =>
        Respond(await _accounting.GstSummaryAsync(from, to, cancellationToken));

    /// <summary>Gives a whole payment back. An online payment goes back through Razorpay; a credit note is issued.</summary>
    [HttpPost("payments/{id:guid}/refund")]
    [Authorize(Policy = Permissions.CollectFees)]
    public async Task<IActionResult> Refund(Guid id, [FromBody] RefundRequest request, CancellationToken cancellationToken) =>
        Respond(await _accounting.RefundAsync(id, request, cancellationToken));

    /// <summary>A receipt, tax invoice or credit note with everything printed on it.</summary>
    [HttpGet("receipts/{id:guid}")]
    [Authorize(Policy = Permissions.SeeRevenue)]
    public async Task<IActionResult> Receipt(Guid id, CancellationToken cancellationToken) =>
        Respond(await _accounting.GetReceiptAsync(id, cancellationToken));

    // ------------------------------------------------------------------ The institute's Razorpay keys

    /// <summary>Whether online payments are set up. The secrets are never sent back.</summary>
    [HttpGet("payment-settings")]
    [Authorize(Roles = Roles.InstituteAdmin)]
    public async Task<IActionResult> GetSettings(CancellationToken cancellationToken) =>
        Respond(await _settings.GetAsync(cancellationToken));

    /// <summary>Saves the institute's own Razorpay keys. Razorpay is asked to accept them first.</summary>
    [HttpPut("payment-settings")]
    [Authorize(Roles = Roles.InstituteAdmin)]
    public async Task<IActionResult> UpdateSettings([FromBody] UpdatePaymentSettingsRequest request, CancellationToken cancellationToken) =>
        Respond(await _settings.UpdateAsync(request, cancellationToken));
}

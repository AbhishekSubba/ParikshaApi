using System.Globalization;
using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Imports;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;

namespace Pariksha.Application.Services;

public sealed class AccountingService : IAccountingService
{
    private readonly IFeeRepository _fees;
    private readonly IPaymentRepository _payments;
    private readonly IRazorpayGateway _gateway;
    private readonly ISecretProtector _secrets;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<RefundRequest> _refundValidator;

    public AccountingService(
        IFeeRepository fees,
        IPaymentRepository payments,
        IRazorpayGateway gateway,
        ISecretProtector secrets,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<RefundRequest> refundValidator)
    {
        _fees = fees;
        _payments = payments;
        _gateway = gateway;
        _secrets = secrets;
        _currentUser = currentUser;
        _clock = clock;
        _refundValidator = refundValidator;
    }

    public async Task<Result<LedgerPageDto>> LedgerAsync(LedgerQuery query, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var window = Window(query);
        if (window.IsFailure)
        {
            return window.Error;
        }

        var (page, pageSize, offset) = Paging.Normalize(query?.Page, query?.PageSize);
        var rows = await _fees.ListLedgerAsync(tenantId, ToFilter(query, window.Value, offset, pageSize), cancellationToken);

        return new LedgerPageDto
        {
            Items = rows.Select(row => row.ToDto()).ToList(),
            Total = rows.Count > 0 ? rows[0].Total : 0,
            Page = page,
            PageSize = pageSize,
        };
    }

    public async Task<Result<string>> ExportLedgerAsync(LedgerQuery query, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var window = Window(query);
        if (window.IsFailure)
        {
            return window.Error;
        }

        var rows = await _fees.ListLedgerAsync(tenantId, ToFilter(query, window.Value, 0, null), cancellationToken);

        static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

        var lines = new List<IReadOnlyList<string>>
        {
            new[]
            {
                "Date", "Receipt", "Credit note", "Student", "For", "Description", "Amount", "Taxable value", "CGST", "SGST", "IGST",
                "Mode", "Method", "Reference", "Status", "Recorded by",
            },
        };
        lines.AddRange(rows.Select(row => (IReadOnlyList<string>)new[]
        {
            row.PaidOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            row.ReceiptNumber ?? string.Empty,
            row.CreditNoteNumber ?? string.Empty,
            row.StudentName,
            row.Kind,
            row.Description,
            Money(row.Amount),
            Money(row.Taxable),
            Money(row.Cgst),
            Money(row.Sgst),
            Money(row.Igst),
            row.Mode,
            row.Method ?? string.Empty,
            row.Reference ?? string.Empty,
            row.Status,
            row.RecordedBy ?? string.Empty,
        }));

        return CsvFormat.Write(lines);
    }

    public async Task<Result<ReceiptDto>> GetReceiptAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var receipt = await _fees.GetReceiptAsync(tenantId, id, null, cancellationToken);
        return receipt is null ? Errors.ReceiptNotFound : receipt.ToDto();
    }

    public async Task<Result<GstSummaryDto>> GstSummaryAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var today = IndiaTime.Today(_clock.UtcNow);
        var last = to ?? today;
        var first = from ?? new DateOnly(IndiaTime.FinancialYear(last), 4, 1);
        if (first > last)
        {
            return Errors.ValidationField("from", "The first day cannot be after the last day.");
        }

        if (last.DayNumber - first.DayNumber > 3 * 366)
        {
            return Errors.ValidationField("from", "Choose a period of up to three years.");
        }

        var rows = await _fees.GetGstSummaryAsync(tenantId, first, last, cancellationToken);
        return new GstSummaryDto { From = first, To = last, Rows = rows.Select(row => row.ToDto()).ToList() };
    }

    public async Task<Result<RefundResultDto>> RefundAsync(Guid paymentId, RefundRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new RefundRequest()) with { Reason = request?.Reason?.Trim() };
        if (await _refundValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var payment = await _payments.FindAsync(tenantId, paymentId, null, null, cancellationToken);
        if (payment is null)
        {
            return Errors.PaymentNotFound;
        }

        if (payment.Status != PaymentStatuses.Paid)
        {
            return Errors.PaymentNotRefundable;
        }

        string? razorpayRefundId = null;
        if (payment.Mode == PaymentModes.Online)
        {
            var settings = await _payments.GetSettingsAsync(tenantId, cancellationToken);
            if (settings is null || string.IsNullOrEmpty(payment.RazorpayPaymentId))
            {
                return Errors.PaymentsNotEnabled;
            }

            var credentials = new RazorpayCredentials(settings.RazorpayKeyId, _secrets.Unprotect(settings.RazorpayKeySecretEnc, settings.KeyVersion));
            var paise = decimal.ToInt64(decimal.Round(payment.Amount * 100m, 0, MidpointRounding.AwayFromZero));
            var refund = await _gateway.RefundAsync(credentials, payment.RazorpayPaymentId, paise, request.Reason ?? "Refund", cancellationToken);
            if (refund.IsFailure)
            {
                return refund.Error;
            }

            razorpayRefundId = refund.Value.Id;
        }

        var refunded = await _payments.RefundAsync(tenantId, paymentId, userId, request.Reason, razorpayRefundId, cancellationToken);
        return refunded.Code switch
        {
            "ok" => new RefundResultDto { CreditNoteNumber = refunded.CreditNoteNumber ?? string.Empty },
            "not_found" => Errors.PaymentNotFound,
            "not_paid" or "already_refunded" => Errors.PaymentNotRefundable,
            _ => throw new InvalidOperationException($"fn_payments_refund answered '{refunded.Code}'."),
        };
    }

    // ------------------------------------------------------------------ Helpers

    /// <summary>The first and last day of the ledger. This month so far when nothing is chosen.</summary>
    private Result<(DateOnly From, DateOnly To)> Window(LedgerQuery? query)
    {
        var today = IndiaTime.Today(_clock.UtcNow);
        var to = query?.To ?? today;
        var from = query?.From ?? new DateOnly(to.Year, to.Month, 1);
        if (from > to)
        {
            return Errors.ValidationField("from", "The first day cannot be after the last day.");
        }

        return Result<(DateOnly From, DateOnly To)>.Success((from, to));
    }

    private static LedgerFilter ToFilter(LedgerQuery? query, (DateOnly From, DateOnly To) window, int offset, int? limit)
    {
        var kind = query?.Kind is PaymentKinds.Series or PaymentKinds.Fee or PaymentKinds.Plan ? query.Kind : null;
        var status = query?.Status is PaymentStatuses.Paid or PaymentStatuses.Refunded ? query.Status : null;
        var search = string.IsNullOrWhiteSpace(query?.Search) ? null : query!.Search!.Trim();
        return new LedgerFilter(window.From, window.To, kind, status, search, offset, limit);
    }
}

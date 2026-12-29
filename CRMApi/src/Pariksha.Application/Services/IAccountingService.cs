using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>The accountant's view: every payment, the receipts, the GST numbers, and refunds.</summary>
public interface IAccountingService
{
    Task<Result<LedgerPageDto>> LedgerAsync(LedgerQuery query, CancellationToken cancellationToken);

    /// <summary>Every payment that matches the filters, as CSV. Not only one page.</summary>
    Task<Result<string>> ExportLedgerAsync(LedgerQuery query, CancellationToken cancellationToken);

    /// <summary>The receipt, tax invoice or credit note, with everything printed on it.</summary>
    Task<Result<ReceiptDto>> GetReceiptAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Taxable value and tax by month and document type, for filing GST.</summary>
    Task<Result<GstSummaryDto>> GstSummaryAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken);

    /// <summary>
    /// Gives a whole payment back. An online payment goes back through Razorpay first; the books are changed only when Razorpay has
    /// accepted it. A credit note is issued, and the series or the instalments are taken back.
    /// </summary>
    Task<Result<RefundResultDto>> RefundAsync(Guid paymentId, RefundRequest request, CancellationToken cancellationToken);
}

using Pariksha.Domain.Crm;

namespace Pariksha.Application.Abstractions;

public sealed record FeeFilter(Guid? StudentId, Guid? BatchId, string? Status, string? Search, DateOnly Today, int Offset, int? Limit);

public sealed record LedgerFilter(DateOnly From, DateOnly To, string? Kind, string? Status, string? Search, int Offset, int? Limit);

/// <summary>Money received outside Razorpay, to be written down.</summary>
public sealed record RecordedPayment(
    Guid Id,
    Guid StudentId,
    Guid ActorId,
    decimal Amount,
    string Mode,
    DateOnly PaidOn,
    string? Reference,
    string? Note);

public interface IFeeRepository
{
    /// <summary>One row for each student on a fee plan, with the status worked out for <see cref="FeeFilter.Today"/>.</summary>
    Task<IReadOnlyList<FeeRowRecord>> ListAsync(Guid tenantId, FeeFilter filter, CancellationToken cancellationToken);

    Task<FeeSummaryRecord> GetSummaryAsync(Guid tenantId, DateOnly today, CancellationToken cancellationToken);

    Task<IReadOnlyList<InstalmentRecord>> ListInstalmentsAsync(Guid tenantId, Guid studentId, DateOnly today, CancellationToken cancellationToken);

    Task<IReadOnlyList<FeePaymentRecord>> ListPaymentsAsync(Guid tenantId, Guid studentId, CancellationToken cancellationToken);

    /// <summary>Writes the payment down, spreads it over the open instalments, oldest first, and issues the receipt.</summary>
    Task<FeeRecordResult> RecordAsync(Guid tenantId, RecordedPayment payment, CancellationToken cancellationToken);

    /// <summary>A receipt, tax invoice or credit note. Pass a student id to read it as that student. Null when not found.</summary>
    Task<ReceiptRecord?> GetReceiptAsync(Guid tenantId, Guid id, Guid? studentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<LedgerRecord>> ListLedgerAsync(Guid tenantId, LedgerFilter filter, CancellationToken cancellationToken);

    Task<IReadOnlyList<GstSummaryRecord>> GetGstSummaryAsync(Guid tenantId, DateOnly from, DateOnly to, CancellationToken cancellationToken);
}

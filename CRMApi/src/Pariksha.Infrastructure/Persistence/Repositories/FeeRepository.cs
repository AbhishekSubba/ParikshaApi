using Pariksha.Application.Abstractions;
using Pariksha.Domain.Crm;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class FeeRepository : IFeeRepository
{
    private readonly IDbExecutor _db;

    public FeeRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<IReadOnlyList<FeeRowRecord>> ListAsync(Guid tenantId, FeeFilter filter, CancellationToken cancellationToken) =>
        _db.QueryAsync<FeeRowRecord>(
            DbScope.ForTenant(tenantId),
            "fn_fees_list",
            new
            {
                tenantId,
                studentId = filter.StudentId,
                batchId = filter.BatchId,
                status = filter.Status,
                search = filter.Search,
                today = filter.Today,
                offset = filter.Offset,
                limit = filter.Limit,
            },
            cancellationToken);

    public async Task<FeeSummaryRecord> GetSummaryAsync(Guid tenantId, DateOnly today, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<FeeSummaryRecord>(
            DbScope.ForTenant(tenantId),
            "fn_fees_summary",
            new { tenantId, today },
            cancellationToken) ?? new FeeSummaryRecord();

    public Task<IReadOnlyList<InstalmentRecord>> ListInstalmentsAsync(Guid tenantId, Guid studentId, DateOnly today, CancellationToken cancellationToken) =>
        _db.QueryAsync<InstalmentRecord>(
            DbScope.ForTenant(tenantId),
            "fn_fees_instalments",
            new { tenantId, studentId, today },
            cancellationToken);

    public Task<IReadOnlyList<FeePaymentRecord>> ListPaymentsAsync(Guid tenantId, Guid studentId, CancellationToken cancellationToken) =>
        _db.QueryAsync<FeePaymentRecord>(
            DbScope.ForTenant(tenantId),
            "fn_fees_payments",
            new { tenantId, studentId },
            cancellationToken);

    public async Task<FeeRecordResult> RecordAsync(Guid tenantId, RecordedPayment payment, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<FeeRecordResult>(
            DbScope.ForTenant(tenantId),
            "fn_fees_record_payment",
            new
            {
                tenantId,
                studentId = payment.StudentId,
                actorId = payment.ActorId,
                paymentId = payment.Id,
                amount = payment.Amount,
                mode = payment.Mode,
                paidOn = payment.PaidOn,
                reference = payment.Reference,
                note = payment.Note,
            },
            cancellationToken) ?? throw new InvalidOperationException("fn_fees_record_payment returned no row.");

    public Task<ReceiptRecord?> GetReceiptAsync(Guid tenantId, Guid id, Guid? studentId, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<ReceiptRecord>(
            DbScope.ForTenant(tenantId),
            "fn_receipts_get",
            new { tenantId, id, studentId },
            cancellationToken);

    public Task<IReadOnlyList<LedgerRecord>> ListLedgerAsync(Guid tenantId, LedgerFilter filter, CancellationToken cancellationToken) =>
        _db.QueryAsync<LedgerRecord>(
            DbScope.ForTenant(tenantId),
            "fn_payments_ledger",
            new
            {
                tenantId,
                @from = filter.From,
                to = filter.To,
                kind = filter.Kind,
                status = filter.Status,
                search = filter.Search,
                offset = filter.Offset,
                limit = filter.Limit,
            },
            cancellationToken);

    public Task<IReadOnlyList<GstSummaryRecord>> GetGstSummaryAsync(Guid tenantId, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        _db.QueryAsync<GstSummaryRecord>(
            DbScope.ForTenant(tenantId),
            "fn_receipts_gst_summary",
            new { tenantId, @from = from, to = to },
            cancellationToken);
}

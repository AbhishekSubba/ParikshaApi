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

public sealed class FeeService : IFeeService
{
    private readonly IFeeRepository _fees;
    private readonly IBatchRepository _batches;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<RecordPaymentRequest> _validator;

    public FeeService(
        IFeeRepository fees,
        IBatchRepository batches,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<RecordPaymentRequest> validator)
    {
        _fees = fees;
        _batches = batches;
        _currentUser = currentUser;
        _clock = clock;
        _validator = validator;
    }

    public async Task<Result<FeePageDto>> ListAsync(FeeQuery query, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var today = IndiaTime.Today(_clock.UtcNow);
        var (page, pageSize, offset) = Paging.Normalize(query?.Page, query?.PageSize);
        var rows = await _fees.ListAsync(tenantId, ToFilter(query, today, offset, pageSize), cancellationToken);
        var summary = await _fees.GetSummaryAsync(tenantId, today, cancellationToken);
        var batches = await _batches.ListAsync(tenantId, cancellationToken);

        return new FeePageDto
        {
            Items = rows.Select(row => row.ToDto()).ToList(),
            Total = rows.Count > 0 ? rows[0].Total : 0,
            Page = page,
            PageSize = pageSize,
            Summary = summary.ToDto(),
            Batches = batches.Select(batch => new BatchOptionDto { Id = batch.Id, Name = batch.Name }).ToList(),
        };
    }

    public async Task<Result<string>> ExportAsync(FeeQuery query, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var today = IndiaTime.Today(_clock.UtcNow);
        var rows = await _fees.ListAsync(tenantId, ToFilter(query, today, 0, null), cancellationToken);

        var lines = new List<IReadOnlyList<string>>
        {
            new[] { "Student", "Batch", "Total fee", "Paid", "Balance", "Next instalment", "Due on", "Status" },
        };
        lines.AddRange(rows.Select(row => (IReadOnlyList<string>)new[]
        {
            row.StudentName,
            row.BatchName ?? string.Empty,
            row.TotalFee.ToString("0.##", CultureInfo.InvariantCulture),
            row.Paid.ToString("0.##", CultureInfo.InvariantCulture),
            row.Balance.ToString("0.##", CultureInfo.InvariantCulture),
            row.NextAmount?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty,
            row.NextDueOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            row.Status,
        }));

        return CsvFormat.Write(lines);
    }

    public async Task<Result<FeePlanDto>> GetPlanAsync(Guid studentId, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        return await ReadPlanAsync(tenantId, studentId, cancellationToken);
    }

    public async Task<Result<FeePlanDto>> RecordPaymentAsync(Guid studentId, RecordPaymentRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new RecordPaymentRequest()) with
        {
            Mode = (request?.Mode ?? string.Empty).Trim(),
            Reference = request?.Reference?.Trim(),
        };

        if (await _validator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var today = IndiaTime.Today(_clock.UtcNow);
        var paidOn = request.PaidOn!.Value;
        if (paidOn > today)
        {
            return Errors.ValidationField("paidOn", "The payment date cannot be in the future.");
        }

        if (paidOn < today.AddDays(-366))
        {
            return Errors.ValidationField("paidOn", "This date is more than a year ago. Ask the admin to enter it.");
        }

        var recorded = await _fees.RecordAsync(
            tenantId,
            new RecordedPayment(
                Guid.CreateVersion7(),
                studentId,
                userId,
                request.Amount,
                request.Mode,
                paidOn,
                string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference,
                null),
            cancellationToken);

        switch (recorded.Code)
        {
            case "ok":
                break;
            case "plan_not_found":
                return Errors.FeePlanNotFound;
            case "exceeds_balance":
                return Errors.PaymentExceedsBalance(recorded.Balance ?? 0m);
            default:
                throw new InvalidOperationException($"fn_fees_record_payment answered '{recorded.Code}'.");
        }

        return await ReadPlanAsync(tenantId, studentId, cancellationToken);
    }

    private async Task<Result<FeePlanDto>> ReadPlanAsync(Guid tenantId, Guid studentId, CancellationToken cancellationToken)
    {
        var today = IndiaTime.Today(_clock.UtcNow);
        var rows = await _fees.ListAsync(tenantId, new FeeFilter(studentId, null, null, null, today, 0, 1), cancellationToken);
        if (rows.Count == 0)
        {
            return Errors.FeePlanNotFound;
        }

        var instalments = await _fees.ListInstalmentsAsync(tenantId, studentId, today, cancellationToken);
        var payments = await _fees.ListPaymentsAsync(tenantId, studentId, cancellationToken);
        return rows[0].ToPlanDto(instalments, payments);
    }

    private static FeeFilter ToFilter(FeeQuery? query, DateOnly today, int offset, int? limit) =>
        new(
            null,
            query?.BatchId,
            FeeStatuses.IsValid(query?.Status) ? query!.Status : null,
            string.IsNullOrWhiteSpace(query?.Search) ? null : query!.Search!.Trim(),
            today,
            offset,
            limit);
}

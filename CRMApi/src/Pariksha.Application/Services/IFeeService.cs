using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>Fee plans and the money the front desk writes down.</summary>
public interface IFeeService
{
    /// <summary>A page of students on a plan, the numbers for everyone on a plan, and the batches to filter by.</summary>
    Task<Result<FeePageDto>> ListAsync(FeeQuery query, CancellationToken cancellationToken);

    /// <summary>Every student that matches the filters, as CSV. Not only one page.</summary>
    Task<Result<string>> ExportAsync(FeeQuery query, CancellationToken cancellationToken);

    /// <summary>The instalments and receipts of one student.</summary>
    Task<Result<FeePlanDto>> GetPlanAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>Writes down money received at the desk. It goes to the oldest open instalment first, and a receipt is issued.</summary>
    Task<Result<FeePlanDto>> RecordPaymentAsync(Guid studentId, RecordPaymentRequest request, CancellationToken cancellationToken);
}

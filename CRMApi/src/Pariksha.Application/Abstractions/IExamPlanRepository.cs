using Pariksha.Domain.Catalog;

namespace Pariksha.Application.Abstractions;

/// <summary>A plan as it is to be saved.</summary>
public sealed record ExamPlanWrite(Guid Id, string Name, string Summary, decimal Price, bool OnSale, IReadOnlyList<ExamPlanItem> Items);

public interface IExamPlanRepository
{
    Task<IReadOnlyList<ExamFreeTests>> ListExamsAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ExamPlanRecord>> ListAsync(Guid tenantId, bool onSaleOnly, CancellationToken cancellationToken);

    /// <summary>Returns one of <see cref="PlanSaveCodes"/>.</summary>
    Task<string> SaveAsync(Guid tenantId, Guid userId, ExamPlanWrite plan, bool isNew, CancellationToken cancellationToken);

    /// <summary>False for an unknown exam.</summary>
    Task<bool> SetFreeTestsAsync(Guid tenantId, Guid userId, string examCode, int count, CancellationToken cancellationToken);

    /// <summary>Null when the plan or the student is not found.</summary>
    Task<StudentPlanGrant?> GiveAsync(Guid tenantId, Guid actorId, Guid studentId, Guid planId, decimal pricePaid, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>False when there is no such active record.</summary>
    Task<bool> RevokeAsync(Guid tenantId, Guid actorId, Guid studentPlanId, CancellationToken cancellationToken);

    Task<IReadOnlyList<StudentPlanRecord>> ListHoldersAsync(Guid tenantId, Guid planId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ExamPlanChangeRecord>> ListChangesAsync(Guid tenantId, int limit, CancellationToken cancellationToken);
}

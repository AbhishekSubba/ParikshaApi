using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>Batches: the class groups an institute runs.</summary>
public interface IBatchService
{
    Task<Result<BatchListDto>> ListAsync(CancellationToken cancellationToken);

    /// <summary>One batch with the series it gives and its newest students.</summary>
    Task<Result<BatchDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Opens a batch. A batch name is used once for each institute.</summary>
    Task<Result<BatchDto>> CreateAsync(CreateBatchRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Puts students who are already on the list into the batch, by their Gmail address. All or nothing: when the seats are not
    /// enough, nobody is added and the answer says how many seats are left.
    /// </summary>
    Task<Result<AddStudentsToBatchResult>> AddStudentsAsync(Guid id, AddStudentsToBatchRequest request, CancellationToken cancellationToken);
}

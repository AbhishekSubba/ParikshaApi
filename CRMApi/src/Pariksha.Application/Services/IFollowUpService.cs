using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>The follow-up board: who to call, chat with or meet, and when.</summary>
public interface IFollowUpService
{
    /// <summary>One week of follow-ups, and the open ones that are late or due today.</summary>
    Task<Result<FollowUpBoardDto>> GetBoardAsync(FollowUpQuery query, CancellationToken cancellationToken);

    Task<Result<FollowUpDto>> ScheduleAsync(Guid leadId, ScheduleFollowUpRequest request, CancellationToken cancellationToken);

    /// <summary>Marks a follow-up as done. Doing it twice is fine.</summary>
    Task<Result<FollowUpDto>> CompleteAsync(Guid id, CancellationToken cancellationToken);
}

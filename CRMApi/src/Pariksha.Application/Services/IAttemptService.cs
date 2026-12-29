using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>What a student does around a test: read the instructions, start, answer, and submit.</summary>
public interface IAttemptService
{
    /// <summary>The instructions screen and whether Start works. Fails with TEST_NOT_FOUND for an unknown test or a draft.</summary>
    Task<Result<TestBriefDto>> GetBriefAsync(Guid testId, CancellationToken cancellationToken);

    /// <summary>
    /// Starts the clock, or returns the attempt that is already running. Fails with NOT_OPEN, TEST_CLOSED, NOT_ENTITLED,
    /// ALREADY_SUBMITTED, TEST_EMPTY or TEST_NOT_FOUND.
    /// </summary>
    Task<Result<StartAttemptResponse>> StartAsync(Guid testId, StartAttemptRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// The paper, the saved answers and the deadline. Fails with ATTEMPT_NOT_FOUND (also for another student's attempt)
    /// or ATTEMPT_SUBMITTED. An attempt found past its time is submitted here and reported as submitted.
    /// </summary>
    Task<Result<AttemptSessionDto>> GetSessionAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the answers that changed. Safe to repeat. Fails with ATTEMPT_NOT_FOUND, ATTEMPT_SUBMITTED or ATTEMPT_ENDED.
    /// </summary>
    Task<Result<SaveAnswersResponse>> SaveAnswersAsync(Guid attemptId, SaveAnswersRequest request, CancellationToken cancellationToken);

    /// <summary>Submits with the final answers. Safe to repeat: a second call returns the first submit's time.</summary>
    Task<Result<SubmitAttemptResponse>> SubmitAsync(Guid attemptId, SubmitAttemptRequest request, CancellationToken cancellationToken);
}

/// <summary>Submits attempts whose time is up. Called by the scheduled job and by the sweep, never by a student.</summary>
public interface IAttemptAutoSubmitter
{
    /// <summary>
    /// Submits one attempt if it is still running and past its deadline. Returns true when this call submitted it.
    /// Calling it for an attempt that is already submitted, or still has time, does nothing.
    /// </summary>
    Task<bool> SubmitExpiredAsync(Guid tenantId, Guid attemptId, CancellationToken cancellationToken);

    /// <summary>Submits every attempt that is past its deadline and grace. Returns how many it submitted.</summary>
    Task<int> SweepAsync(CancellationToken cancellationToken);
}

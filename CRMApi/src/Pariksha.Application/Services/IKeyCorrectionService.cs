using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>
/// What an institute does when an answer key turns out to be wrong after students have taken the test: correct the key
/// on the record, score everyone again, and release the results when they were held back.
/// </summary>
public interface IKeyCorrectionService
{
    /// <summary>
    /// Changes the correct answer of a question that students have already answered (the question editor refuses this),
    /// keeps the old answer and the reason in an audit row, and scores the affected attempts again in the background.
    /// 404 QUESTION_NOT_FOUND, 409 QUESTION_NOT_LOCKED or KEY_UNCHANGED, 422 KEY_INVALID.
    /// </summary>
    Task<Result<CorrectKeyResponse>> CorrectKeyAsync(Guid questionId, CorrectKeyRequest request, CancellationToken cancellationToken);

    /// <summary>The work of a rescore: scores the attempts again and reports progress. Called by the background job, or inline when jobs are off.</summary>
    Task RunRescoreAsync(Guid tenantId, Guid? testId, Guid? questionId, Guid? correctionId, CancellationToken cancellationToken);

    /// <summary>Scores every attempt of a test again with the key as it is now. 404 TEST_NOT_FOUND.</summary>
    Task<Result<RescoreResponse>> RescoreTestAsync(Guid testId, CancellationToken cancellationToken);

    /// <summary>Lets students see the results of a test whose policy holds them back. 404 TEST_NOT_FOUND, 409 TEST_NOT_ENDED.</summary>
    Task<Result<PublishResultsResponse>> PublishResultsAsync(Guid testId, CancellationToken cancellationToken);
}

/// <summary>The reports students send about questions, for the teachers who own them.</summary>
public interface IQuestionIssueService
{
    Task<Result<PagedResult<QuestionIssueDto>>> ListAsync(QuestionIssueQuery query, CancellationToken cancellationToken);

    /// <summary>Marks a report as dealt with. Doing it twice is fine. 404 ISSUE_NOT_FOUND.</summary>
    Task<Result> ResolveAsync(Guid issueId, CancellationToken cancellationToken);
}

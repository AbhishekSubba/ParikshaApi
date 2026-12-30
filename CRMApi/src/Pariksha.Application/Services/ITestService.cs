using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

public interface ITestService
{
    /// <summary>One page of tests: live ones first, then what is coming up, then finished tests.</summary>
    Task<Result<PagedResult<AdminTestRowDto>>> ListAsync(TestListQuery query, CancellationToken cancellationToken);

    /// <summary>A test with its sections and questions, for the builder. Fails with TEST_NOT_FOUND.</summary>
    Task<Result<TestDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Which subjects the signed-in person may make tests of.</summary>
    Task<Result<MyTestSubjectsDto>> GetMySubjectsAsync(CancellationToken cancellationToken);

    /// <summary>Saves a new test as a draft.</summary>
    Task<Result<TestDetailDto>> CreateAsync(SaveTestRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Saves changes to a test that has not opened. When a teacher changes a test that was sent or approved, it goes back to draft and is
    /// checked again. Fails with TEST_NOT_FOUND, TEST_LOCKED or TEST_NOT_YOUR_SUBJECT.
    /// </summary>
    Task<Result<TestDetailDto>> UpdateAsync(Guid id, SaveTestRequest request, CancellationToken cancellationToken);

    /// <summary>Sends a complete draft to the Admins. Fails with TEST_NOT_READY (details.test lists what is missing).</summary>
    Task<Result<TestDetailDto>> SubmitAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Verifies a test that was sent, so it may go live. Only an Admin or the SuperAdmin.</summary>
    Task<Result<TestDetailDto>> ApproveAsync(Guid id, ApproveTestRequest request, CancellationToken cancellationToken);

    /// <summary>Sends a test back with a note, also one that is approved or scheduled but not open yet. Only an Admin or the SuperAdmin.</summary>
    Task<Result<TestDetailDto>> RequestChangesAsync(Guid id, RequestChangesRequest request, CancellationToken cancellationToken);

    /// <summary>Makes an approved test live, now or at a time to come. Fails with TEST_NOT_APPROVED.</summary>
    Task<Result<TestDetailDto>> PublishAsync(Guid id, PublishTestRequest request, CancellationToken cancellationToken);

    /// <summary>Ends a live test: nobody new can start it. Fails with TEST_NOT_LIVE.</summary>
    Task<Result<TestDetailDto>> CloseAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Puts questions from the bank into the sections of a test that has not opened, each into the section that takes its subject.</summary>
    Task<Result<AddQuestionsToTestResult>> AddQuestionsAsync(Guid id, AddQuestionsToTestRequest request, CancellationToken cancellationToken);
}

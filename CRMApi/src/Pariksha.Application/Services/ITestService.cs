using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

public interface ITestService
{
    /// <summary>One page of tests: live ones first, then what is coming up, then finished tests.</summary>
    Task<Result<PagedResult<AdminTestRowDto>>> ListAsync(TestListQuery query, CancellationToken cancellationToken);

    /// <summary>A test with its sections and questions, for the builder. Fails with TEST_NOT_FOUND.</summary>
    Task<Result<TestDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Saves a new test as a draft.</summary>
    Task<Result<TestDetailDto>> CreateAsync(SaveTestRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Saves changes to a test that has not opened. A scheduled test stays scheduled while it is complete and goes
    /// back to draft when the change leaves it short. Fails with TEST_NOT_FOUND or TEST_LOCKED.
    /// </summary>
    Task<Result<TestDetailDto>> UpdateAsync(Guid id, SaveTestRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the test and opens it for students. A null id saves a new test. Fails with TEST_NOT_READY (details.test
    /// lists what is missing), TEST_NOT_FOUND or TEST_LOCKED.
    /// </summary>
    Task<Result<TestDetailDto>> ScheduleAsync(Guid? id, ScheduleTestRequest request, CancellationToken cancellationToken);

    /// <summary>Puts questions from the bank into the sections of a test that has not opened, each into the section that takes its subject.</summary>
    Task<Result<AddQuestionsToTestResult>> AddQuestionsAsync(Guid id, AddQuestionsToTestRequest request, CancellationToken cancellationToken);
}

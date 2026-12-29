using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Assessment;

namespace Pariksha.Application.Services;

/// <summary>What the access check found out about a test and a student.</summary>
/// <param name="Context">The test as the student meets it. Null for an unknown test.</param>
public sealed record TestAccessEvaluation(TestAccessContext? Context, AccessDecision Decision);

/// <summary>
/// Whether a student may start a test: it is open, and the student is in because it is free, they hold the series,
/// or they are in a batch that has it. How many attempts they have used is checked where the attempt starts.
/// </summary>
public interface ITestAccessService
{
    Task<TestAccessEvaluation> EvaluateAsync(Guid tenantId, Guid testId, Guid studentId, CancellationToken cancellationToken);

    /// <summary>The answer for the signed-in student. Fails with TEST_NOT_FOUND for an unknown test or a draft.</summary>
    Task<Result<TestAccessDto>> GetForCurrentStudentAsync(Guid testId, CancellationToken cancellationToken);
}

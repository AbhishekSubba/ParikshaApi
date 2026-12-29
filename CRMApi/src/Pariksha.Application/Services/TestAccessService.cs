using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Assessment;

namespace Pariksha.Application.Services;

public sealed class TestAccessService : ITestAccessService
{
    private readonly ITestRepository _tests;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public TestAccessService(ITestRepository tests, ICurrentUser currentUser, IClock clock)
    {
        _tests = tests;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<TestAccessEvaluation> EvaluateAsync(Guid tenantId, Guid testId, Guid studentId, CancellationToken cancellationToken)
    {
        var context = await _tests.GetAccessContextAsync(tenantId, testId, studentId, cancellationToken);
        return new TestAccessEvaluation(context, TestAccessRules.Decide(context, _clock.UtcNow));
    }

    public async Task<Result<TestAccessDto>> GetForCurrentStudentAsync(Guid testId, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } studentId)
        {
            return Errors.TenantRequired;
        }

        var evaluation = await EvaluateAsync(tenantId, testId, studentId, cancellationToken);
        if (evaluation.Decision.Denial == AccessDenial.NotFound || evaluation.Context is null)
        {
            return Errors.TestNotFound;
        }

        var context = evaluation.Context;
        return new TestAccessDto
        {
            TestId = context.TestId,
            CanStart = evaluation.Decision.Allowed,
            Reason = ReasonFor(evaluation.Decision.Denial),
            Entitlement = evaluation.Decision.Entitlement,
            OpensAt = context.OpensAt,
            ClosesAt = context.ClosesAt,
            DurationMinutes = context.DurationMinutes,
            MaxAttempts = context.MaxAttempts,

            // Only a student who has to buy needs to know which series to buy.
            SeriesId = evaluation.Decision.Denial == AccessDenial.NotEntitled ? context.SeriesId : null,
        };
    }

    public static string ReasonFor(AccessDenial denial) => denial switch
    {
        AccessDenial.None => "ok",
        AccessDenial.NotFound => "not_found",
        AccessDenial.NotOpenYet => "not_open_yet",
        AccessDenial.WindowClosed => "closed",
        AccessDenial.NotEntitled => "not_entitled",
        _ => "not_found",
    };
}

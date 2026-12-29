using Pariksha.Domain.Assessment;
using Pariksha.Domain.Attempts;

namespace Pariksha.Domain.Tests;

public class StartEligibilityTests
{
    [Fact]
    public void A_student_who_may_enter_and_has_attempts_left_can_start()
    {
        var decision = StartEligibility.Decide(false, AccessDenial.None, attemptsUsed: 0, maxAttempts: 1, questionCount: 90);

        Assert.True(decision.CanStart);
        Assert.Equal("ok", decision.Reason);
    }

    [Fact]
    public void A_running_attempt_can_always_be_picked_up_again()
    {
        foreach (var denial in Enum.GetValues<AccessDenial>())
        {
            var decision = StartEligibility.Decide(true, denial, attemptsUsed: 1, maxAttempts: 1, questionCount: 90);

            Assert.True(decision.CanStart, $"A running attempt should resume even when access says {denial}.");
            Assert.Equal("ok", decision.Reason);
        }
    }

    [Theory]
    [InlineData(AccessDenial.NotOpenYet, "not_open_yet")]
    [InlineData(AccessDenial.WindowClosed, "closed")]
    [InlineData(AccessDenial.NotEntitled, "not_entitled")]
    [InlineData(AccessDenial.NotFound, "not_found")]
    public void Without_a_running_attempt_the_access_denial_is_the_reason(AccessDenial denial, string reason)
    {
        var decision = StartEligibility.Decide(false, denial, attemptsUsed: 0, maxAttempts: 1, questionCount: 90);

        Assert.False(decision.CanStart);
        Assert.Equal(reason, decision.Reason);
    }

    [Theory]
    [InlineData(AccessDenial.None)]
    [InlineData(AccessDenial.WindowClosed)]
    [InlineData(AccessDenial.NotEntitled)]
    public void Using_every_attempt_comes_before_the_other_reasons(AccessDenial denial)
    {
        var decision = StartEligibility.Decide(false, denial, attemptsUsed: 2, maxAttempts: 2, questionCount: 90);

        Assert.False(decision.CanStart);
        Assert.Equal("limit_reached", decision.Reason);
    }

    [Fact]
    public void A_test_with_no_questions_cannot_be_started()
    {
        var decision = StartEligibility.Decide(false, AccessDenial.None, attemptsUsed: 0, maxAttempts: 1, questionCount: 0);

        Assert.False(decision.CanStart);
        Assert.Equal("no_questions", decision.Reason);
    }

    [Fact]
    public void One_attempt_of_two_used_leaves_one()
    {
        Assert.True(StartEligibility.Decide(false, AccessDenial.None, attemptsUsed: 1, maxAttempts: 2, questionCount: 10).CanStart);
    }
}

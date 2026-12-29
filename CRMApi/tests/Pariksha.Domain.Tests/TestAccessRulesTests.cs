using Pariksha.Domain.Assessment;

namespace Pariksha.Domain.Tests;

public class TestAccessRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static TestAccessContext Context(
        string status = "live",
        string mode = "series",
        DateTimeOffset? opens = null,
        DateTimeOffset? closes = null,
        bool free = false,
        DateTimeOffset? subscriptionUntil = null,
        bool inBatch = false) => new()
    {
        TestId = Guid.NewGuid(),
        SeriesId = Guid.NewGuid(),
        AccessMode = mode,
        Status = status,
        OpensAt = opens ?? Now.AddHours(-1),
        ClosesAt = closes ?? Now.AddHours(2),
        DurationMinutes = 180,
        MaxAttempts = 1,
        SubmitGraceSeconds = 30,
        IsFree = free,
        SubscriptionValidUntil = subscriptionUntil,
        InBatch = inBatch,
    };

    [Fact]
    public void An_unknown_test_or_a_draft_is_not_found()
    {
        Assert.Equal(AccessDenial.NotFound, TestAccessRules.Decide(null, Now).Denial);
        Assert.Equal(AccessDenial.NotFound, TestAccessRules.Decide(Context(status: "draft"), Now).Denial);
        Assert.Equal(AccessDenial.NotFound, TestAccessRules.Decide(new TestAccessContext { Status = "scheduled", OpensAt = null }, Now).Denial);
    }

    [Fact]
    public void A_test_that_has_not_opened_cannot_be_started()
    {
        var decision = TestAccessRules.Decide(Context(status: "scheduled", opens: Now.AddMinutes(5), closes: Now.AddHours(4), free: true), Now);

        Assert.Equal(AccessDenial.NotOpenYet, decision.Denial);
        Assert.False(decision.Allowed);
    }

    [Fact]
    public void The_test_opens_at_the_exact_opening_time()
    {
        Assert.True(TestAccessRules.Decide(Context(opens: Now, free: true), Now).Allowed);
    }

    [Fact]
    public void A_closed_window_cannot_be_started_even_by_a_free_student()
    {
        Assert.Equal(AccessDenial.WindowClosed, TestAccessRules.Decide(Context(status: "closed", free: true), Now).Denial);
        Assert.Equal(AccessDenial.WindowClosed, TestAccessRules.Decide(Context(status: "archived", free: true), Now).Denial);
        Assert.Equal(AccessDenial.WindowClosed, TestAccessRules.Decide(Context(closes: Now, free: true), Now).Denial);
    }

    [Fact]
    public void A_free_test_is_open_to_everyone()
    {
        var decision = TestAccessRules.Decide(Context(mode: "free", free: true), Now);

        Assert.True(decision.Allowed);
        Assert.Equal(Entitlements.Free, decision.Entitlement);
    }

    [Fact]
    public void One_of_the_free_tests_of_a_series_is_open_without_buying()
    {
        var decision = TestAccessRules.Decide(Context(free: true), Now);

        Assert.Equal(Entitlements.Free, decision.Entitlement);
    }

    [Fact]
    public void A_paid_test_needs_a_subscription_that_has_not_run_out()
    {
        Assert.Equal(AccessDenial.NotEntitled, TestAccessRules.Decide(Context(), Now).Denial);

        var held = TestAccessRules.Decide(Context(subscriptionUntil: Now.AddDays(30)), Now);
        Assert.True(held.Allowed);
        Assert.Equal(Entitlements.Subscription, held.Entitlement);

        Assert.Equal(AccessDenial.NotEntitled, TestAccessRules.Decide(Context(subscriptionUntil: Now), Now).Denial);
        Assert.Equal(AccessDenial.NotEntitled, TestAccessRules.Decide(Context(subscriptionUntil: Now.AddDays(-1)), Now).Denial);
    }

    [Fact]
    public void A_student_of_a_batch_that_has_the_series_gets_in()
    {
        var decision = TestAccessRules.Decide(Context(inBatch: true), Now);

        Assert.True(decision.Allowed);
        Assert.Equal(Entitlements.Batch, decision.Entitlement);
    }

    [Fact]
    public void A_test_open_to_batches_takes_only_those_batches()
    {
        // Even a free preview rule and a subscription do not open a batch-only test.
        Assert.Equal(AccessDenial.NotEntitled, TestAccessRules.Decide(Context(mode: "batches", free: true, subscriptionUntil: Now.AddDays(30)), Now).Denial);

        var inside = TestAccessRules.Decide(Context(mode: "batches", inBatch: true), Now);
        Assert.True(inside.Allowed);
        Assert.Equal(Entitlements.Batch, inside.Entitlement);
    }

    [Fact]
    public void Free_is_named_before_subscription_when_both_apply()
    {
        Assert.Equal(Entitlements.Free, TestAccessRules.Decide(Context(free: true, subscriptionUntil: Now.AddDays(30)), Now).Entitlement);
    }
}

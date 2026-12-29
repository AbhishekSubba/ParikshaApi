namespace Pariksha.Domain.Assessment;

/// <summary>Why a student cannot start a test. None means they can.</summary>
public enum AccessDenial
{
    None,

    /// <summary>No such test, or a draft the students are not meant to know about.</summary>
    NotFound,

    NotOpenYet,

    /// <summary>The window has closed, so no new attempt can start.</summary>
    WindowClosed,

    /// <summary>The test is not free for this student and they have not bought the series or joined the batch.</summary>
    NotEntitled,
}

/// <summary>How a student gets in.</summary>
public static class Entitlements
{
    public const string Free = "free";
    public const string Subscription = "subscription";
    public const string Batch = "batch";
}

public sealed record AccessDecision(AccessDenial Denial, string? Entitlement)
{
    public bool Allowed => Denial == AccessDenial.None;
}

/// <summary>
/// Whether a student may start a test now. It looks at the test's window and at how the student could get in; how many
/// attempts they have used is the attempt module's question.
/// </summary>
public static class TestAccessRules
{
    public static AccessDecision Decide(TestAccessContext? context, DateTimeOffset now)
    {
        if (context is null || context.Status == TestStatuses.Draft || context.OpensAt is null)
        {
            return new AccessDecision(AccessDenial.NotFound, null);
        }

        if (context.OpensAt > now)
        {
            return new AccessDecision(AccessDenial.NotOpenYet, null);
        }

        if (context.Status is TestStatuses.Closed or TestStatuses.Archived || (context.ClosesAt is { } closes && closes <= now))
        {
            return new AccessDecision(AccessDenial.WindowClosed, null);
        }

        var entitlement = EntitlementFor(context, now);
        return entitlement is null
            ? new AccessDecision(AccessDenial.NotEntitled, null)
            : new AccessDecision(AccessDenial.None, entitlement);
    }

    /// <summary>
    /// A test open to batches takes only those batches. Any other test takes whoever it is free to, whoever holds a
    /// subscription to its series, and the students of a batch that was given the series.
    /// </summary>
    public static string? EntitlementFor(TestAccessContext context, DateTimeOffset now)
    {
        if (context.AccessMode == AccessModes.Batches)
        {
            return context.InBatch ? Entitlements.Batch : null;
        }

        if (context.IsFree)
        {
            return Entitlements.Free;
        }

        if (context.SubscriptionValidUntil is { } until && until > now)
        {
            return Entitlements.Subscription;
        }

        return context.InBatch ? Entitlements.Batch : null;
    }
}

namespace Pariksha.Domain.Assessment;

/// <summary>When a test is open. The window is the time students may start; the duration is how long one attempt lasts.</summary>
public static class TestWindow
{
    /// <summary>
    /// With no closing time the test stays open, so a student can take it on any day. A closing time that would not leave room for one
    /// whole attempt is moved out until it does.
    /// </summary>
    public static DateTimeOffset? ClosesAt(DateTimeOffset? opensAt, int durationMinutes, DateTimeOffset? requestedClose)
    {
        if (opensAt is not { } opens || requestedClose is not { } requested)
        {
            return null;
        }

        var shortest = opens.AddMinutes(durationMinutes);
        return requested > shortest ? requested : shortest;
    }

    /// <summary>The status a test has at a given moment. The same rule as fn_test_effective_status.</summary>
    public static string EffectiveStatus(string stored, DateTimeOffset? opensAt, DateTimeOffset? closesAt, DateTimeOffset now)
    {
        if (stored is TestStatuses.Scheduled or TestStatuses.Live && closesAt is { } close && close <= now)
        {
            return TestStatuses.Closed;
        }

        if (stored == TestStatuses.Scheduled && opensAt is { } opens && opens <= now)
        {
            return TestStatuses.Live;
        }

        return stored;
    }
}

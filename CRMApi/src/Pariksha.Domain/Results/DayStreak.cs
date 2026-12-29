namespace Pariksha.Domain.Results;

/// <summary>India time. The institutes and their students count their days in it, and India has no daylight saving.</summary>
public static class IndiaTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromMinutes(330);

    /// <summary>The calendar day it is in India at this moment.</summary>
    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(now.ToOffset(Offset).DateTime);

    /// <summary>The calendar day in India of this moment.</summary>
    public static DateOnly DayOf(DateTimeOffset moment) => Today(moment);
}

/// <summary>The "day streak" of the student's home: how many days in a row the student has finished a test.</summary>
public static class DayStreak
{
    /// <summary>
    /// The run of consecutive days with a finished test that ends today. A student who has not sat a test yet today
    /// keeps the streak that ended yesterday, so it only breaks once a whole day has gone by without one.
    /// </summary>
    public static int Count(IEnumerable<DateOnly> activeDays, DateOnly today)
    {
        var days = new HashSet<DateOnly>(activeDays);
        var cursor = days.Contains(today) ? today : today.AddDays(-1);

        var streak = 0;
        while (days.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }

        return streak;
    }
}

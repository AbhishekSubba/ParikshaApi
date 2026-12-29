using System.Globalization;

namespace Pariksha.Domain.Crm;

/// <summary>
/// Days, weeks and financial years as people in India count them. The database keeps UTC; the screens, the instalment
/// due dates and the receipts all speak Indian time (UTC+5:30, no daylight saving).
/// </summary>
public static class IndiaTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromMinutes(330);

    public static DateOnly Today(DateTimeOffset utcNow) => DateOnly.FromDateTime(utcNow.ToOffset(Offset).DateTime);

    /// <summary>The first moment of an Indian day, as an exact instant.</summary>
    public static DateTimeOffset StartOf(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), Offset);

    /// <summary>The Monday of the week the day falls in. Weeks run Monday to Sunday.</summary>
    public static DateOnly WeekStart(DateOnly day)
    {
        var back = ((int)day.DayOfWeek + 6) % 7;
        return day.AddDays(-back);
    }

    /// <summary>
    /// What the screens send for a date and time: "2026-12-05T16:00" means 4 pm in India. A value that carries its own
    /// offset or a Z is taken as given.
    /// </summary>
    public static bool TryParseDateTime(string? value, out DateTimeOffset result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var text = value.Trim();
        var hasZone = text.EndsWith('Z') || text.EndsWith('z') || HasNumericOffset(text);
        if (hasZone)
        {
            return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
        }

        if (!DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            return false;
        }

        result = new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Offset);
        return true;
    }

    /// <summary>"+05:30" or "-0800" after the time part.</summary>
    private static bool HasNumericOffset(string text)
    {
        var time = text.IndexOf('T');
        if (time < 0)
        {
            return false;
        }

        var tail = text[time..];
        return tail.Contains('+') || tail.LastIndexOf('-') > 0;
    }

    /// <summary>The financial year a day falls in, named by the calendar year it starts in. April 2026 to March 2027 is 2026.</summary>
    public static int FinancialYear(DateOnly day) => day.Month >= 4 ? day.Year : day.Year - 1;
}

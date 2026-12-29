namespace Pariksha.Infrastructure.Persistence;

/// <summary>
/// Makes a C# value safe to send to PostgreSQL. Every point-in-time column is timestamptz, and Npgsql writes that type only
/// from a UTC value: a DateTimeOffset with an offset such as +05:30 (for example "2026-12-18T00:26:00+05:30" in a request
/// body) or a DateTime that is not UTC makes it throw. Dapper does not apply a type handler to DateTimeOffset, which it
/// already knows, so the conversion is done here, in the one place every argument passes through (DbExecutor).
/// </summary>
internal static class ParameterValues
{
    public static object? ToDatabase(object? value) => value switch
    {
        null => null,
        DateTimeOffset offset => offset.UtcDateTime,
        DateTime dateTime => ToUtc(dateTime),
        DateTimeOffset[] offsets => offsets.Select(offset => offset.UtcDateTime).ToArray(),
        DateTime[] dateTimes => dateTimes.Select(ToUtc).ToArray(),
        IEnumerable<DateTimeOffset> offsets => offsets.Select(offset => offset.UtcDateTime).ToArray(),
        IEnumerable<DateTime> dateTimes => dateTimes.Select(ToUtc).ToArray(),
        _ => value,
    };

    // A local time is converted. A time with no kind (such as JSON without an offset) is read as UTC, because the API stores UTC only.
    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };
}

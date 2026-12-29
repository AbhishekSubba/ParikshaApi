using Pariksha.Infrastructure.Persistence;

namespace Pariksha.Infrastructure.Tests;

public sealed class ParameterValuesTests
{
    [Fact]
    public void An_offset_time_becomes_the_same_moment_in_UTC()
    {
        // 18 Dec 2026, 00:26 in India is 18:56 the day before in UTC. Npgsql refuses to write the +05:30 form.
        var local = new DateTimeOffset(2026, 12, 18, 0, 26, 0, TimeSpan.FromHours(5.5));

        var result = Assert.IsType<DateTime>(ParameterValues.ToDatabase(local));

        Assert.Equal(DateTimeKind.Utc, result.Kind);
        Assert.Equal(new DateTime(2026, 12, 17, 18, 56, 0, DateTimeKind.Utc), result);
    }

    [Fact]
    public void A_UTC_offset_time_keeps_its_moment()
    {
        var utc = new DateTimeOffset(2026, 12, 17, 18, 56, 0, TimeSpan.Zero);

        var result = Assert.IsType<DateTime>(ParameterValues.ToDatabase(utc));

        Assert.Equal(utc.UtcDateTime, result);
        Assert.Equal(DateTimeKind.Utc, result.Kind);
    }

    [Fact]
    public void A_nullable_offset_time_is_converted_when_it_has_a_value()
    {
        DateTimeOffset? local = new DateTimeOffset(2026, 12, 18, 0, 26, 0, TimeSpan.FromHours(5.5));

        var result = Assert.IsType<DateTime>(ParameterValues.ToDatabase(local));

        Assert.Equal(new DateTime(2026, 12, 17, 18, 56, 0, DateTimeKind.Utc), result);
    }

    [Fact]
    public void A_missing_value_stays_missing()
    {
        Assert.Null(ParameterValues.ToDatabase(null));
    }

    [Fact]
    public void A_local_DateTime_is_converted_to_UTC()
    {
        var local = new DateTime(2026, 12, 18, 0, 26, 0, DateTimeKind.Local);

        var result = Assert.IsType<DateTime>(ParameterValues.ToDatabase(local));

        Assert.Equal(DateTimeKind.Utc, result.Kind);
        Assert.Equal(local.ToUniversalTime(), result);
    }

    [Fact]
    public void A_DateTime_without_a_kind_is_read_as_UTC()
    {
        var unspecified = new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Unspecified);

        var result = Assert.IsType<DateTime>(ParameterValues.ToDatabase(unspecified));

        Assert.Equal(DateTimeKind.Utc, result.Kind);
        Assert.Equal(unspecified.Ticks, result.Ticks);
    }

    [Fact]
    public void A_list_of_offset_times_is_converted_one_by_one()
    {
        var list = new List<DateTimeOffset>
        {
            new(2026, 12, 18, 0, 26, 0, TimeSpan.FromHours(5.5)),
            new(2026, 12, 18, 6, 0, 0, TimeSpan.Zero),
        };

        var result = Assert.IsType<DateTime[]>(ParameterValues.ToDatabase(list));

        Assert.Equal(
            new[] { new DateTime(2026, 12, 17, 18, 56, 0, DateTimeKind.Utc), new DateTime(2026, 12, 18, 6, 0, 0, DateTimeKind.Utc) },
            result);
    }

    [Fact]
    public void Other_values_pass_through_unchanged()
    {
        var id = Guid.NewGuid();
        var ids = new List<Guid> { id };

        Assert.Equal("text", ParameterValues.ToDatabase("text"));
        Assert.Equal(5, ParameterValues.ToDatabase(5));
        Assert.Equal(id, ParameterValues.ToDatabase(id));
        Assert.Same(ids, ParameterValues.ToDatabase(ids));
        Assert.Equal(new DateOnly(2026, 12, 18), ParameterValues.ToDatabase(new DateOnly(2026, 12, 18)));
    }
}

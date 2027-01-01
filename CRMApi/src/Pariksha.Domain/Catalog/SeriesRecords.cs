namespace Pariksha.Domain.Catalog;

/// <summary>A test series with its counts. From fn_series_list.</summary>
public sealed class SeriesRecord
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string ExamCode { get; init; } = string.Empty;
    public string Tagline { get; init; } = string.Empty;
    public string DescriptionHtml { get; init; } = string.Empty;
    public string[] Features { get; init; } = [];
    public string Status { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public decimal Mrp { get; init; }
    public int ValidityMonths { get; init; }
    public int FreeTestCount { get; init; }

    /// <summary>Tests that are scheduled, live or finished. Drafts do not count.</summary>
    public int TestCount { get; init; }

    public int Enrolled { get; init; }
    public string[] Languages { get; init; } = [];
    public int FullCount { get; init; }
    public int ChapterCount { get; init; }
    public int SectionalCount { get; init; }
    public DateTimeOffset? NextTestAt { get; init; }
    public DateTimeOffset? StartsAt { get; init; }

    /// <summary>test-series or previous-year.</summary>
    public string Kind { get; init; } = SeriesKinds.TestSeries;
}

/// <summary>The id and public address of a series that was just created. From fn_series_create.</summary>
public sealed class SeriesCreated
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
}

/// <summary>A series in a drop-down. From fn_series_options.</summary>
public sealed class SeriesOptionRecord
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string ExamCode { get; init; } = string.Empty;
    public string Kind { get; init; } = SeriesKinds.TestSeries;
}

/// <summary>The totals above the series list. From fn_series_summary.</summary>
public sealed class SeriesSummaryRecord
{
    public int SeriesCount { get; init; }
    public int Enrolments { get; init; }
    public decimal EarnedThisYear { get; init; }
}

/// <summary>A test as the public series page lists it. From fn_series_tests.</summary>
public sealed class SeriesTestRecord
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public DateTimeOffset? OpensAt { get; init; }
    public int QuestionCount { get; init; }
    public int DurationMinutes { get; init; }

    /// <summary>Null when the test stays open.</summary>
    public DateTimeOffset? ClosesAt { get; init; }

    public int? ExamYear { get; init; }
    public int? PaperNo { get; init; }

    /// <summary>One of the free tests of its exam.</summary>
    public bool IsFree { get; init; }
}

/// <summary>A coupon code. From fn_coupons_list and fn_coupons_find. EndsAt is the first moment it no longer works.</summary>
public sealed class CouponRecord
{
    public Guid Id { get; init; }
    public Guid? SeriesId { get; init; }

    /// <summary>Set when the coupon is for a yearly exam plan.</summary>
    public Guid? ExamPlanId { get; init; }

    public string Code { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public decimal Value { get; init; }
    public int UsedCount { get; init; }
    public int? MaxUses { get; init; }
    public bool Active { get; init; }
    public DateTimeOffset StartsAt { get; init; }
    public DateTimeOffset? EndsAt { get; init; }
}

/// <summary>The result of giving a student a series. From fn_subscriptions_grant.</summary>
public sealed class SubscriptionGrant
{
    public Guid Id { get; init; }
    public DateTimeOffset ValidUntil { get; init; }

    /// <summary>True when the student already had the series and the end date moved out.</summary>
    public bool Extended { get; init; }
}

/// <summary>A student found by email. From fn_students_find_by_emails.</summary>
public sealed class StudentLookup
{
    public Guid Id { get; init; }
    public string EmailKey { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
}

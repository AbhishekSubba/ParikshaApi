using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

/// <summary>A coupon code. The same shape as the React app's Coupon: exactly one of percentOff and amountOff is set.</summary>
public sealed record CouponDto
{
    public string Code { get; init; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? PercentOff { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? AmountOff { get; init; }

    public int Used { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? EndsOn { get; init; }
}

/// <summary>A series on the public pages. The same shape as the React app's TestSeries.</summary>
public record TestSeriesDto
{
    public Guid Id { get; init; }

    /// <summary>Used in the public address: /test-series/jee-main-2027</summary>
    public string Slug { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;
    public string Exam { get; init; } = string.Empty;

    /// <summary>test-series, or previous-year for papers that are free for everyone.</summary>
    public string Kind { get; init; } = string.Empty;

    public string Tagline { get; init; } = string.Empty;
    public int TestCount { get; init; }
    public int FreeTestCount { get; init; }

    /// <summary>Selling price in rupees, GST included.</summary>
    public decimal Price { get; init; }

    /// <summary>Maximum retail price in rupees.</summary>
    public decimal Mrp { get; init; }

    public int ValidityMonths { get; init; }

    /// <summary>draft or published.</summary>
    public string Status { get; init; } = string.Empty;

    public int Enrolled { get; init; }
    public IReadOnlyList<string> Features { get; init; } = [];
    public IReadOnlyList<string> Languages { get; init; } = [];

    /// <summary>One line for the card, for example "25 full tests and 60 chapter tests".</summary>
    public string TestSummary { get; init; } = string.Empty;

    /// <summary>When the next test opens. Null while the series has not started, or when every test is already open.</summary>
    public DateTimeOffset? NextTestAt { get; init; }

    /// <summary>Set only while the series has not started yet.</summary>
    public DateTimeOffset? StartsAt { get; init; }
}

/// <summary>A series in the admin list: the public one with its coupons.</summary>
public sealed record AdminSeriesDto : TestSeriesDto
{
    public IReadOnlyList<CouponDto> Coupons { get; init; } = [];
}

/// <summary>A series in a drop-down. Teachers use it too, so it carries no money.</summary>
public sealed record SeriesOptionDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Exam { get; init; } = string.Empty;

    /// <summary>test-series or previous-year.</summary>
    public string Kind { get; init; } = string.Empty;
}

public sealed record AdminSeriesSummaryDto
{
    public int SeriesCount { get; init; }
    public int Enrolments { get; init; }

    /// <summary>Rupees taken in this year.</summary>
    public decimal EarnedThisYear { get; init; }
}

public sealed record AdminSeriesListDto
{
    public IReadOnlyList<AdminSeriesDto> Items { get; init; } = [];
    public AdminSeriesSummaryDto Summary { get; init; } = new();
}

/// <summary>A test as shown on the public series page. The same shape as the React app's SeriesTestPreview.</summary>
public sealed record SeriesTestPreviewDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;

    /// <summary>full, chapter or sectional.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Free tests can be attempted without buying.</summary>
    public bool IsFree { get; init; }

    public DateTimeOffset OpensAt { get; init; }

    /// <summary>When it stops taking new students. Null when it stays open.</summary>
    public DateTimeOffset? ClosesAt { get; init; }

    public int QuestionCount { get; init; }
    public int DurationMinutes { get; init; }

    /// <summary>The year and paper of the earlier exam it was made from, if it was.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ExamYear { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PaperNo { get; init; }
}

public sealed record TestSeriesDetailDto : TestSeriesDto
{
    public string Description { get; init; } = string.Empty;
    public IReadOnlyList<SeriesTestPreviewDto> Tests { get; init; } = [];
}

/// <summary>A plan on the pricing page. The same shape as the React app's PricingPlan.</summary>
public sealed record PricingPlanDto
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Tag { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public string PriceNote { get; init; } = string.Empty;
    public IReadOnlyList<string> Features { get; init; } = [];
    public bool Highlighted { get; init; }
    public string Cta { get; init; } = string.Empty;

    /// <summary>browse or buy.</summary>
    public string Action { get; init; } = string.Empty;
}

public sealed record CreateSeriesRequest
{
    public string Name { get; init; } = string.Empty;
    public string Exam { get; init; } = string.Empty;

    /// <summary>test-series (the default) or previous-year. A previous-year series is free, so its price and MRP are ignored.</summary>
    public string? Kind { get; init; }

    public decimal Price { get; init; }
    public decimal Mrp { get; init; }
    public int ValidityMonths { get; init; }
}

public sealed record UpdateSeriesRequest
{
    public string Name { get; init; } = string.Empty;
    public string Tagline { get; init; } = string.Empty;

    /// <summary>draft or published.</summary>
    public string Status { get; init; } = string.Empty;
}

public sealed record UpdatePricingRequest
{
    public decimal Price { get; init; }
    public decimal Mrp { get; init; }
    public int ValidityMonths { get; init; }
    public int FreeTestCount { get; init; }
}

public sealed record CreateCouponRequest
{
    public string Code { get; init; } = string.Empty;

    /// <summary>percent or amount.</summary>
    public string Kind { get; init; } = string.Empty;

    public decimal Value { get; init; }

    /// <summary>The last day the coupon works, in India. Leave it out for no end date.</summary>
    public DateOnly? EndsOn { get; init; }

    /// <summary>How many students may use it. Leave it out for no limit.</summary>
    public int? MaxUses { get; init; }
}

/// <summary>The price a student would pay for a series, with a coupon if one was given.</summary>
public sealed record QuoteDto
{
    public Guid SeriesId { get; init; }
    public decimal Price { get; init; }
    public decimal Discount { get; init; }
    public decimal Payable { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CouponCode { get; init; }
}

/// <summary>Gives students a series without payment, by email.</summary>
public sealed record GrantSeriesRequest
{
    public IReadOnlyList<string> Emails { get; init; } = [];

    /// <summary>The last day of access, in India. Leave it out to give the series's own length, counted from today.</summary>
    public DateOnly? ValidUntil { get; init; }
}

public sealed record GrantSeriesResult
{
    /// <summary>Students who got the series for the first time.</summary>
    public int Granted { get; init; }

    /// <summary>Students who already had it and now have it for longer.</summary>
    public int Extended { get; init; }

    /// <summary>Emails that no student has signed up with.</summary>
    public IReadOnlyList<string> NotFound { get; init; } = [];
}

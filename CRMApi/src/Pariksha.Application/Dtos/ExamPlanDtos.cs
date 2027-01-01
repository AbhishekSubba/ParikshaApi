using System.Text.Json;
using System.Text.Json.Serialization;
using Pariksha.Domain.Catalog;

namespace Pariksha.Application.Dtos;

public sealed record ExamFreeTestsDto
{
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public int FreeTestCount { get; init; }
}

/// <summary>What visitors see: the free tests of every exam and the plans on sale.</summary>
public sealed record ExamPlanCatalogueDto
{
    public IReadOnlyList<ExamFreeTestsDto> Exams { get; init; } = [];
    public IReadOnlyList<ExamPlanDto> Plans { get; init; } = [];
}

public sealed record ExamPlanDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public int ValidityMonths { get; init; }
    public IReadOnlyList<ExamPlanItem> Items { get; init; } = [];

    /// <summary>What a combo saves against the single plans of its exams. Null when there is nothing to show.</summary>
    public decimal? Saving { get; init; }
}

/// <summary>The price a student would pay for a plan, with a coupon if one was given.</summary>
public sealed record ExamPlanQuoteDto
{
    public Guid PlanId { get; init; }
    public string Name { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public decimal Discount { get; init; }
    public decimal Payable { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CouponCode { get; init; }
}

public sealed record AdminExamPlanDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public int ValidityMonths { get; init; }
    public bool OnSale { get; init; }
    public int TimesGiven { get; init; }
    public IReadOnlyList<ExamPlanItem> Items { get; init; } = [];
    public IReadOnlyList<CouponDto> Coupons { get; init; } = [];
}

public sealed record AdminExamPlanListDto
{
    public IReadOnlyList<ExamFreeTestsDto> Exams { get; init; } = [];
    public IReadOnlyList<AdminExamPlanDto> Plans { get; init; } = [];
}

public sealed record SaveExamPlanRequest
{
    public string Name { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public bool OnSale { get; init; }
    public IReadOnlyList<ExamPlanItem> Items { get; init; } = [];
}

public sealed record SetFreeTestsRequest
{
    public int FreeTestCount { get; init; }
}

public sealed record GivePlanRequest
{
    public IReadOnlyList<string> Emails { get; init; } = [];

    /// <summary>What each of these students paid. 0 when the plan is given free.</summary>
    public decimal PricePaid { get; init; }
}

public sealed record GivePlanResult
{
    public int Given { get; init; }

    /// <summary>Students who already had the plan: the new time starts when the old one ends.</summary>
    public int Extended { get; init; }

    public IReadOnlyList<string> NotFound { get; init; } = [];
}

public sealed record ExamPlanChangeDto
{
    public string Action { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string? StudentName { get; init; }
    public JsonElement? OldValue { get; init; }
    public JsonElement? NewValue { get; init; }
    public string? ChangedByName { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

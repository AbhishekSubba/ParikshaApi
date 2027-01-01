using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

/// <summary>A card on the public pricing page. The same shape as the React app's PricingPlan. What an Admin hid is left out of the answer.</summary>
public sealed record PricingPlanDto
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Tag { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Summary { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Price { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PriceNote { get; init; }

    public IReadOnlyList<string> Features { get; init; } = [];
    public bool Highlighted { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Cta { get; init; }

    /// <summary>browse or buy.</summary>
    public string Action { get; init; } = string.Empty;
}

/// <summary>A line of a card and whether visitors see it.</summary>
public sealed record PlanFeatureDto
{
    public string Text { get; init; } = string.Empty;
    public bool Shown { get; init; }
}

/// <summary>A card as an Admin edits it, with what is hidden.</summary>
public sealed record AdminPricingPlanDto
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Tag { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public string PriceNote { get; init; } = string.Empty;
    public IReadOnlyList<PlanFeatureDto> Features { get; init; } = [];
    public bool Highlighted { get; init; }
    public string Cta { get; init; } = string.Empty;

    /// <summary>browse or buy.</summary>
    public string Action { get; init; } = string.Empty;

    public bool Visible { get; init; }

    /// <summary>Any of tag, summary, price and button.</summary>
    public IReadOnlyList<string> HiddenParts { get; init; } = [];
}

public record UpdatePricingPlanRequest
{
    public string Name { get; init; } = string.Empty;
    public string Tag { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public string PriceNote { get; init; } = string.Empty;
    public IReadOnlyList<PlanFeatureDto> Features { get; init; } = [];
    public bool Highlighted { get; init; }
    public string Cta { get; init; } = string.Empty;
    public bool Visible { get; init; }
    public IReadOnlyList<string> HiddenParts { get; init; } = [];
}

public sealed record CreatePricingPlanRequest : UpdatePricingPlanRequest
{
    /// <summary>browse or buy.</summary>
    public string Action { get; init; } = string.Empty;
}

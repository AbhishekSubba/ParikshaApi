namespace Pariksha.Domain.Catalog;

/// <summary>A card of the pricing page with everything an Admin wrote, also what is hidden. From fn_pricing_plans_list.</summary>
public sealed class PricingPlanRecord
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Tag { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public string PriceNote { get; init; } = string.Empty;
    public string[] Features { get; init; } = [];

    /// <summary>The lines of Features that are kept but not shown.</summary>
    public string[] HiddenFeatures { get; init; } = [];

    public bool Highlighted { get; init; }
    public string Cta { get; init; } = string.Empty;

    /// <summary>browse or buy.</summary>
    public string Action { get; init; } = string.Empty;

    public bool IsVisible { get; init; }

    /// <summary>See <see cref="PlanParts"/>.</summary>
    public string[] HiddenParts { get; init; } = [];
}

/// <summary>The parts of a card an Admin can hide. The name always shows, and the lines are hidden one by one.</summary>
public static class PlanParts
{
    public const string Tag = "tag";
    public const string Summary = "summary";

    /// <summary>The price and the note beside it.</summary>
    public const string Price = "price";

    public const string Button = "button";

    public static bool IsValid(string? value) => value is Tag or Summary or Price or Button;
}

/// <summary>Where the button of a card leads. It is chosen when the card is made.</summary>
public static class PlanActions
{
    /// <summary>To the list of series.</summary>
    public const string Browse = "browse";

    /// <summary>To sign-in.</summary>
    public const string Buy = "buy";

    public static bool IsValid(string? value) => value is Browse or Buy;
}

public static class PlanLimits
{
    /// <summary>Also counts the cards that are switched off.</summary>
    public const int MaxCards = 12;

    public const int MaxNameLength = 60;
    public const int MaxTagLength = 30;
    public const int MaxSummaryLength = 200;
    public const int MaxPriceNoteLength = 40;
    public const int MaxCtaLength = 40;
    public const int MaxFeatures = 12;
    public const int MaxFeatureLength = 120;
}

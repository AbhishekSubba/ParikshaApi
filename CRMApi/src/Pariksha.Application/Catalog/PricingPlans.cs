using Pariksha.Application.Dtos;

namespace Pariksha.Application.Catalog;

/// <summary>
/// The three plans on the public pricing page. They are the same for every institute, so they are not stored. The text and
/// prices are the React app's mocks/pricing.ts.
/// </summary>
public static class PricingPlans
{
    public static IReadOnlyList<PricingPlanDto> All { get; } =
    [
        new PricingPlanDto
        {
            Id = "plan-single",
            Name = "Single series",
            Tag = "One exam",
            Summary = "Everything for one exam, for one year.",
            Price = 2999,
            PriceNote = "per series",
            Highlighted = false,
            Cta = "Choose a series",
            Action = "browse",
            Features =
            [
                "All full tests and chapter tests",
                "Rank, percentile and topic analysis",
                "Solutions for every question",
                "Bookmarks and practice sets",
                "Valid for 12 months",
            ],
        },
        new PricingPlanDto
        {
            Id = "plan-all-access",
            Name = "All-access",
            Tag = "Best value",
            Summary = "Every test series on Pariksha4U for a full year.",
            Price = 7999,
            PriceNote = "for 12 months",
            Highlighted = true,
            Cta = "Get all-access",
            Action = "buy",
            Features =
            [
                "Every series, current and new",
                "Everything in Single series",
                "Live all-India ranking on every test",
                "Priority doubt support on WhatsApp",
                "Valid for 12 months",
            ],
        },
        new PricingPlanDto
        {
            Id = "plan-crash",
            Name = "Crash course",
            Tag = "60 days",
            Summary = "High-yield tests for the last two months.",
            Price = 1499,
            PriceNote = "for 60 days",
            Highlighted = false,
            Cta = "Start crash course",
            Action = "buy",
            Features =
            [
                "12 full-length mock tests",
                "Previous year question sets",
                "Rank, percentile and topic analysis",
                "Solutions for every question",
                "Ends 60 days after you start",
            ],
        },
    ];
}

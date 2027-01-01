namespace Pariksha.Domain.Catalog;

/// <summary>A yearly plan as the database holds it. From fn_exam_plans_list.</summary>
public sealed class ExamPlanRecord
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public int ValidityMonths { get; init; }
    public bool IsOnSale { get; init; }

    /// <summary>How many times students got it. Above 0, what the plan holds can no longer change.</summary>
    public int TimesGiven { get; init; }

    /// <summary>A JSON list of <see cref="ExamPlanItem"/>.</summary>
    public string Items { get; init; } = "[]";
}

/// <summary>A whole exam (ExamCode) or one series (SeriesId) that a plan holds.</summary>
public sealed record ExamPlanItem
{
    public string? ExamCode { get; init; }
    public Guid? SeriesId { get; init; }

    /// <summary>Filled when the item is read.</summary>
    public string? SeriesName { get; init; }

    /// <summary>For a combo: how many of the exam's free tests its card names. Null means all of them.</summary>
    public int? FreeTests { get; init; }
}

/// <summary>An exam and how many of its tests are free. From fn_exam_plans_exams.</summary>
public sealed class ExamFreeTests
{
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public int FreeTestCount { get; init; }
}

/// <summary>One time a student got a plan. From fn_student_plans_list.</summary>
public sealed class StudentPlanRecord
{
    public Guid Id { get; init; }
    public string StudentName { get; init; } = string.Empty;
    public string StudentEmail { get; init; } = string.Empty;
    public decimal PricePaid { get; init; }
    public DateTimeOffset ValidFrom { get; init; }
    public DateTimeOffset ValidUntil { get; init; }

    /// <summary>active or revoked. An active one past ValidUntil has ended.</summary>
    public string Status { get; init; } = string.Empty;

    public string? GivenByName { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>A line of the change log. From fn_exam_plan_changes_list. The values are JSON.</summary>
public sealed class ExamPlanChangeRecord
{
    public string Action { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string? StudentName { get; init; }
    public string? OldValue { get; init; }
    public string? NewValue { get; init; }
    public string? ChangedByName { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>The result of giving a student a plan. From fn_student_plans_give.</summary>
public sealed class StudentPlanGrant
{
    public Guid Id { get; init; }
    public DateTimeOffset ValidFrom { get; init; }
    public DateTimeOffset ValidUntil { get; init; }

    /// <summary>True when the student already had the plan, so this time starts when that one ends.</summary>
    public bool Extended { get; init; }
}

/// <summary>What fn_exam_plans_save answers.</summary>
public static class PlanSaveCodes
{
    public const string Ok = "ok";
    public const string NotFound = "not_found";
    public const string DuplicateName = "duplicate_name";
    public const string UnknownItem = "unknown_item";
    public const string Locked = "locked";
}

public static class ExamPlanRules
{
    public const int MaxNameLength = 80;
    public const int MaxSummaryLength = 200;
    public const int MaxItems = 20;
    public const int MaxFreeTests = 100;

    /// <summary>The free tests a combo names in total, unless the Admin chooses other numbers.</summary>
    public const int ComboFreeTests = 5;

    /// <summary>Shares the combo's free tests between its exams, the later ones taking the remainder: 2 exams get 2 and 3.</summary>
    public static int[] SplitFreeTests(int exams) =>
        Enumerable.Range(0, exams)
            .Select(index => (ComboFreeTests / exams) + (index >= exams - (ComboFreeTests % exams) ? 1 : 0))
            .ToArray();

    /// <summary>
    /// What a combo saves against buying the single-exam plans of its exams. Null for anything but a combo of whole exams, when one of
    /// them has no plan of its own on sale, or when the combo is not cheaper.
    /// </summary>
    public static decimal? Saving(decimal price, IReadOnlyList<ExamPlanItem> items, IEnumerable<(decimal Price, IReadOnlyList<ExamPlanItem> Items)> onSale)
    {
        if (items.Count < 2 || items.Any(item => item.ExamCode is null))
        {
            return null;
        }

        var singles = onSale
            .Where(plan => plan.Items.Count == 1 && plan.Items[0].ExamCode is not null)
            .GroupBy(plan => plan.Items[0].ExamCode!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Min(plan => plan.Price), StringComparer.Ordinal);

        var apart = 0m;
        foreach (var item in items)
        {
            if (!singles.TryGetValue(item.ExamCode!, out var single))
            {
                return null;
            }

            apart += single;
        }

        return apart > price ? apart - price : null;
    }
}

namespace Pariksha.Domain.Crm;

/// <summary>One payment on a fee quote. The first is paid at admission and has no date on the quote.</summary>
public sealed record QuoteInstalment(int No, decimal Amount, DateOnly? DueOn);

/// <summary>The rules of fee quotes: what a family pays and how the payments are laid out. Mirrors the React app's lib/quote.ts.</summary>
public static class FeeMath
{
    /// <summary>The fee after the scholarship, in whole rupees (half a rupee rounds up, like the database).</summary>
    public static decimal Payable(decimal courseFee, decimal scholarshipPercent) =>
        Math.Round(courseFee * (100m - scholarshipPercent) / 100m, 0, MidpointRounding.AwayFromZero);

    /// <summary>
    /// The first payment and the number of payments a new lead is quoted with, from what they would pay.
    /// Under ₹20,000 it is one payment. Under ₹60,000 it is two, half now. Above that it is three, two fifths now.
    /// </summary>
    public static (decimal AdmissionPayment, int InstalmentCount) DefaultTerms(decimal payable)
    {
        if (payable < 20000m)
        {
            return (payable, 1);
        }

        if (payable < 60000m)
        {
            return (RoundTo(payable * 0.5m, 500m), 2);
        }

        return (RoundTo(payable * 0.4m, 1000m), 3);
    }

    /// <summary>
    /// The payments a family makes. The first is paid at admission. The rest are equal parts, rounded to ₹100, on the 15th of each
    /// following month. The last takes the rounding, so the parts always add up to the fee. <paramref name="today"/> is the Indian date.
    /// </summary>
    public static IReadOnlyList<QuoteInstalment> Schedule(decimal payable, decimal admissionPayment, int instalmentCount, DateOnly today)
    {
        if (instalmentCount <= 1)
        {
            return [new QuoteInstalment(1, payable, null)];
        }

        var first = Math.Min(admissionPayment, payable);
        var rest = payable - first;
        var parts = instalmentCount - 1;
        var each = RoundTo(rest / parts, 100m);

        var schedule = new List<QuoteInstalment> { new(1, first, null) };
        var left = rest;
        for (var n = 1; n <= parts; n++)
        {
            var amount = n == parts ? left : each;
            schedule.Add(new QuoteInstalment(n + 1, amount, FifteenthAfter(today, n)));
            left -= amount;
        }

        return schedule;
    }

    /// <summary>
    /// The same plan as the database stores it: every payment has a day. The one at admission is due today.
    /// This is what fn_leads_admit receives.
    /// </summary>
    public static IReadOnlyList<QuoteInstalment> AdmissionPlan(decimal payable, decimal admissionPayment, int instalmentCount, DateOnly today) =>
        Schedule(payable, admissionPayment, instalmentCount, today)
            .Select(part => part with { DueOn = part.DueOn ?? today })
            .ToList();

    /// <summary>Rounds to the nearest multiple, with halves going up.</summary>
    public static decimal RoundTo(decimal value, decimal multiple) =>
        Math.Round(value / multiple, 0, MidpointRounding.AwayFromZero) * multiple;

    /// <summary>The 15th of the month that is <paramref name="monthsAhead"/> months after today's month.</summary>
    public static DateOnly FifteenthAfter(DateOnly today, int monthsAhead) =>
        new DateOnly(today.Year, today.Month, 1).AddMonths(monthsAhead).AddDays(14);
}

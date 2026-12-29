namespace Pariksha.Domain.Crm;

/// <summary>What a GST-inclusive amount is made of.</summary>
public sealed record GstParts(decimal Taxable, decimal Cgst, decimal Sgst, decimal Igst)
{
    public decimal Total => Taxable + Cgst + Sgst + Igst;
}

/// <summary>
/// The split the database makes when it issues a tax invoice (fn_receipts_issue). This copy lets the receipt screen and the tests
/// check the rule in C#: amounts include GST; same state means half central and half state tax, each rounded down to the paisa,
/// with the leftover paisa staying in the taxable value; another state means all integrated tax.
/// </summary>
public static class GstSplit
{
    public static GstParts Split(decimal total, decimal ratePercent, bool sameState)
    {
        if (ratePercent <= 0m)
        {
            return new GstParts(total, 0m, 0m, 0m);
        }

        var taxable = Math.Round(total * 100m / (100m + ratePercent), 2, MidpointRounding.AwayFromZero);
        var tax = total - taxable;

        if (!sameState)
        {
            return new GstParts(taxable, 0m, 0m, tax);
        }

        var half = decimal.Truncate(tax / 2m * 100m) / 100m;
        return new GstParts(total - 2m * half, half, half, 0m);
    }
}

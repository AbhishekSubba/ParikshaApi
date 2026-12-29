namespace Pariksha.Domain.Crm;

/// <summary>
/// Document numbers: R/2627/000001 (receipt), INV/2627/000001 (tax invoice), CN/2627/000001 (credit note).
/// 2627 is the financial year April 2026 to March 2027. The counter starts again at 1 each year, for each institute and type.
/// </summary>
public static class ReceiptNumbers
{
    public static string Prefix(string docType) => docType switch
    {
        ReceiptTypes.TaxInvoice => "INV",
        ReceiptTypes.CreditNote => "CN",
        _ => "R",
    };

    public static string Format(string docType, int financialYear, int sequence) =>
        $"{Prefix(docType)}/{financialYear % 100:00}{(financialYear + 1) % 100:00}/{sequence:000000}";
}

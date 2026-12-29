using Pariksha.Domain.Identity;

namespace Pariksha.Domain.Reports;

/// <summary>
/// One Excel report an institute can download. The columns named in <see cref="NumberColumns"/> are written as numbers, so the accountant can
/// add them up; every other column is text, so "007" and phone numbers stay as they were.
/// </summary>
public sealed record ReportDefinition(
    string Type,
    string Title,
    string Description,
    string Permission,
    IReadOnlyList<string> Filters,
    IReadOnlyList<string> NumberColumns);

/// <summary>The reports and who may run them. A person may run a report when their role holds its permission.</summary>
public static class ReportCatalog
{
    public const string Students = "students";
    public const string Leads = "leads";
    public const string FeeDues = "fee-dues";
    public const string Payments = "payments";
    public const string GstSummary = "gst-summary";

    public static IReadOnlyList<ReportDefinition> All { get; } =
    [
        new(
            Students,
            "Students",
            "Every student with batch, series, tests taken and average percentile.",
            Permissions.ViewStudents,
            ["batchId", "status", "search"],
            ["Tests taken", "Average percentile"]),
        new(
            Leads,
            "Leads",
            "Every lead with stage, source, counsellor and next follow-up. Phone numbers are hidden.",
            Permissions.ViewLeads,
            ["search"],
            ["Payable fee"]),
        new(
            FeeDues,
            "Fee dues",
            "Each student's total fee, what was paid, the balance and the next instalment.",
            Permissions.SeeRevenue,
            ["batchId", "status", "search"],
            ["Total fee", "Paid", "Balance", "Next instalment"]),
        new(
            Payments,
            "Payments (ledger)",
            "Every payment in a period with its receipt number and tax split.",
            Permissions.SeeRevenue,
            ["from", "to", "status", "search"],
            ["Amount", "Taxable value", "CGST", "SGST", "IGST"]),
        new(
            GstSummary,
            "GST summary",
            "Taxable value and tax by month and document type, for filing GST.",
            Permissions.SeeRevenue,
            ["from", "to"],
            ["Documents", "Taxable value", "CGST", "SGST", "IGST", "Total"]),
    ];

    public static ReportDefinition? Find(string? type) =>
        string.IsNullOrWhiteSpace(type) ? null : All.FirstOrDefault(report => report.Type == type.Trim().ToLowerInvariant());

    /// <summary>The reports a role may run, in the order of the catalog.</summary>
    public static IReadOnlyList<ReportDefinition> For(string? role) =>
        All.Where(report => RolePermissions.Has(role, report.Permission)).ToList();
}

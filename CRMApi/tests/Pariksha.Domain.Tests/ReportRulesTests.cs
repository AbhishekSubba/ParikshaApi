using Pariksha.Domain.Identity;
using Pariksha.Domain.Reports;

namespace Pariksha.Domain.Tests;

public sealed class DocumentFormatTests
{
    [Theory]
    [InlineData(0, "INR 0.00")]
    [InlineData(5, "INR 5.00")]
    [InlineData(999, "INR 999.00")]
    [InlineData(1000, "INR 1,000.00")]
    [InlineData(12345.5, "INR 12,345.50")]
    [InlineData(123456, "INR 1,23,456.00")]
    [InlineData(1234567.891, "INR 12,34,567.89")]
    [InlineData(10000000, "INR 1,00,00,000.00")]
    [InlineData(99.999, "INR 100.00")]
    [InlineData(0.005, "INR 0.01")]
    [InlineData(-1500, "-INR 1,500.00")]
    public void Rupees_are_written_with_indian_grouping_and_two_decimals(double amount, string expected)
    {
        Assert.Equal(expected, DocumentFormat.Inr((decimal)amount));
    }

    [Theory]
    [InlineData("RCT/2026-27/0001", "RCT-2026-27-0001")]
    [InlineData("CN/2026-27/0003", "CN-2026-27-0003")]
    [InlineData("  two   words ", "two-words")]
    [InlineData("under_score-and-dash", "under_score-and-dash")]
    [InlineData("../../etc/passwd", "etc-passwd")]
    [InlineData("a\\b:c*d?e", "a-b-c-d-e")]
    [InlineData("ünïcode", "n-code")]
    public void A_file_name_keeps_only_letters_digits_dashes_and_underscores(string name, string expected)
    {
        Assert.Equal(expected, DocumentFormat.FileName(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("///")]
    [InlineData("ü")]
    public void A_name_with_nothing_usable_gets_the_fallback(string? name)
    {
        Assert.Equal("document", DocumentFormat.FileName(name));
        Assert.Equal("receipt", DocumentFormat.FileName(name, "receipt"));
    }

    [Fact]
    public void A_very_long_name_is_cut_without_a_trailing_dash()
    {
        var name = new string('a', 79) + "/" + new string('b', 40);

        var result = DocumentFormat.FileName(name);

        Assert.True(result.Length <= 80);
        Assert.False(result.EndsWith('-'));
        Assert.StartsWith(new string('a', 79), result);
    }
}

public sealed class ReportCatalogTests
{
    [Fact]
    public void Every_report_has_a_unique_type_a_title_and_a_permission_that_exists()
    {
        Assert.Equal(5, ReportCatalog.All.Count);
        Assert.Equal(ReportCatalog.All.Count, ReportCatalog.All.Select(report => report.Type).Distinct().Count());
        Assert.All(ReportCatalog.All, report =>
        {
            Assert.False(string.IsNullOrWhiteSpace(report.Title));
            Assert.False(string.IsNullOrWhiteSpace(report.Description));
            Assert.Contains(report.Permission, Permissions.All);
            Assert.NotEmpty(report.NumberColumns);
        });
    }

    [Theory]
    [InlineData("students")]
    [InlineData("Students")]
    [InlineData("  FEE-DUES ")]
    [InlineData("gst-summary")]
    public void A_report_is_found_by_its_type_whatever_the_case(string type)
    {
        Assert.NotNull(ReportCatalog.Find(type));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("secrets")]
    [InlineData("students.xlsx")]
    public void An_unknown_type_is_not_found(string? type)
    {
        Assert.Null(ReportCatalog.Find(type));
    }

    [Theory]
    [InlineData(Roles.Admin, 5)]
    [InlineData(Roles.Accounts, 4)]
    [InlineData(Roles.Counsellor, 2)]
    [InlineData(Roles.Teacher, 1)]
    [InlineData(Roles.Student, 0)]
    [InlineData(Roles.SuperAdmin, 5)]
    [InlineData(Roles.Guest, 0)]
    [InlineData(null, 0)]
    public void A_role_gets_the_reports_its_permissions_allow(string? role, int count)
    {
        Assert.Equal(count, ReportCatalog.For(role).Count);
    }

    [Fact]
    public void Money_reports_need_the_permission_to_see_revenue()
    {
        foreach (var type in new[] { ReportCatalog.FeeDues, ReportCatalog.Payments, ReportCatalog.GstSummary })
        {
            Assert.Equal(Permissions.SeeRevenue, ReportCatalog.Find(type)!.Permission);
        }
    }
}

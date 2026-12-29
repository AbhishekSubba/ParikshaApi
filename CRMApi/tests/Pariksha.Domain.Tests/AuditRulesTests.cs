using Pariksha.Domain.Auditing;
using Pariksha.Domain.Identity;

namespace Pariksha.Domain.Tests;

public sealed class AuditRulesTests
{
    [Theory]
    [InlineData("AdminStaff", "admin-staff")]
    [InlineData("ExportLedger", "export-ledger")]
    [InlineData("Create", "create")]
    [InlineData("CRMFile", "crm-file")]
    [InlineData("CsvExport", "csv-export")]
    [InlineData("Receipt2Pdf", "receipt2-pdf")]
    [InlineData("already-kebab", "already-kebab")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Names_become_lower_case_words_with_dashes(string? name, string expected)
    {
        Assert.Equal(expected, AuditRules.Kebab(name));
    }

    [Fact]
    public void An_action_is_named_after_its_controller_and_method()
    {
        Assert.Equal("admin-staff.create", AuditRules.ActionName("AdminStaff", "Create"));
        Assert.Equal("crm-payments.export-ledger", AuditRules.ActionName("CrmPayments", "ExportLedger"));
    }

    [Theory]
    [InlineData("POST", true)]
    [InlineData("put", true)]
    [InlineData("Patch", true)]
    [InlineData("DELETE", true)]
    [InlineData("GET", false)]
    [InlineData("HEAD", false)]
    [InlineData("OPTIONS", false)]
    [InlineData(null, false)]
    public void Only_these_methods_change_something(string? method, bool expected)
    {
        Assert.Equal(expected, AuditRules.IsWrite(method));
    }

    [Theory]
    [InlineData("GET", "Export", true)]
    [InlineData("GET", "ExportLedger", true)]
    [InlineData("GET", "RevealPhone", true)]
    [InlineData("GET", "DownloadPdf", true)]
    [InlineData("GET", "List", false)]
    [InlineData("GET", "Get", false)]
    [InlineData("POST", "Export", false)]
    [InlineData("GET", "", false)]
    [InlineData("GET", null, false)]
    public void Only_reads_that_hand_out_personal_data_or_the_books_are_written_down(string method, string? action, bool expected)
    {
        Assert.Equal(expected, AuditRules.IsSensitiveRead(method, action));
    }

    [Theory]
    [InlineData(Roles.InstituteAdmin, "POST", 201, "AdminStaff", "Create", true)]
    [InlineData(Roles.Teacher, "PUT", 200, "Questions", "Update", true)]
    [InlineData(Roles.Accounts, "DELETE", 204, "CrmFees", "Remove", true)]
    [InlineData(Roles.Accounts, "GET", 200, "CrmPayments", "ExportLedger", true)]
    [InlineData(Roles.Counsellor, "GET", 200, "CrmLeads", "RevealPhone", true)]
    [InlineData(Roles.SuperAdmin, "POST", 201, "PlatformTenants", "Create", true)]
    public void Staff_actions_that_worked_are_written_down(string role, string method, int status, string controller, string action, bool expected)
    {
        Assert.Equal(expected, AuditRules.ShouldRecord(method, status, role, controller, action));
    }

    [Theory]
    [InlineData(null, "POST", 200, "AdminStaff", "Create")]
    [InlineData("", "POST", 200, "AdminStaff", "Create")]
    [InlineData(Roles.Student, "POST", 200, "Attempts", "Save")]
    [InlineData(Roles.InstituteAdmin, "POST", 400, "AdminStaff", "Create")]
    [InlineData(Roles.InstituteAdmin, "POST", 403, "AdminStaff", "Create")]
    [InlineData(Roles.InstituteAdmin, "POST", 422, "AdminStaff", "Create")]
    [InlineData(Roles.InstituteAdmin, "POST", 500, "AdminStaff", "Create")]
    [InlineData(Roles.InstituteAdmin, "POST", 199, "AdminStaff", "Create")]
    [InlineData(Roles.InstituteAdmin, "POST", 302, "AdminStaff", "Create")]
    [InlineData(Roles.InstituteAdmin, "GET", 200, "AdminStaff", "List")]
    [InlineData(Roles.InstituteAdmin, "POST", 200, "Auth", "Logout")]
    [InlineData(Roles.InstituteAdmin, "POST", 200, "Health", "Ping")]
    public void Failures_reads_students_and_sign_in_are_not_written_down(string? role, string method, int status, string controller, string action)
    {
        Assert.False(AuditRules.ShouldRecord(method, status, role, controller, action));
    }

    [Theory]
    [InlineData("api/v1/admin/staff/{id:guid}", "api/v1/admin/staff/{id}")]
    [InlineData("/api/v1/crm/fees/{studentId:guid}/payments/", "api/v1/crm/fees/{studentId}/payments")]
    [InlineData("api/v1/x/{id:guid}/y/{name:minlength(3)}", "api/v1/x/{id}/y/{name}")]
    [InlineData("api/v1/x/{id?}", "api/v1/x/{id}")]
    [InlineData("api/v1/x/{*path}", "api/v1/x/{*path}")]
    [InlineData("api/v1/admin/audit", "api/v1/admin/audit")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void A_route_loses_its_constraints(string? template, string expected)
    {
        Assert.Equal(expected, AuditRules.CleanTemplate(template));
    }

    private static readonly Guid One = Guid.Parse("00000000-0000-7000-8000-000000000001");
    private static readonly Guid Two = Guid.Parse("00000000-0000-7000-8000-000000000002");

    [Fact]
    public void The_record_is_the_route_value_called_id()
    {
        var values = new[]
        {
            new KeyValuePair<string, string?>("controller", "AdminStaff"),
            new KeyValuePair<string, string?>("studentId", One.ToString()),
            new KeyValuePair<string, string?>("Id", Two.ToString()),
        };

        Assert.Equal(Two, AuditRules.PickEntityId(values));
    }

    [Fact]
    public void Without_an_id_the_first_value_that_ends_in_id_is_used()
    {
        var values = new[]
        {
            new KeyValuePair<string, string?>("action", "Refund"),
            new KeyValuePair<string, string?>("studentId", One.ToString()),
            new KeyValuePair<string, string?>("campaignId", Two.ToString()),
        };

        Assert.Equal(One, AuditRules.PickEntityId(values));
    }

    [Fact]
    public void An_address_that_names_no_record_gives_none()
    {
        var values = new[]
        {
            new KeyValuePair<string, string?>("controller", "AdminStaff"),
            new KeyValuePair<string, string?>("slug", One.ToString()),
            new KeyValuePair<string, string?>("studentId", "not-a-guid"),
            new KeyValuePair<string, string?>("id", null),
        };

        Assert.Null(AuditRules.PickEntityId(values));
        Assert.Null(AuditRules.PickEntityId([]));
    }
}

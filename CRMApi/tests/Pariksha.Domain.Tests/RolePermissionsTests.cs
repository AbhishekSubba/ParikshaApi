using Pariksha.Domain.Identity;

namespace Pariksha.Domain.Tests;

/// <summary>
/// The expected lists below are copied from the "byRole" table in the React app (src/lib/permissions.ts).
/// If someone changes one side and not the other, one of these tests fails.
/// </summary>
public sealed class RolePermissionsTests
{
    public static TheoryData<string, string[]> Matrix => new()
    {
        { Roles.Student, [] },
        { Roles.Guest, [] },
        { Roles.Applicant, [] },
        { Roles.SuperAdmin, [.. Permissions.All] },
        { Roles.Teacher, ["view-students", "edit-questions", "publish-tests"] },
        { Roles.Counsellor, ["view-students", "view-leads", "edit-leads", "send-whatsapp"] },
        { Roles.Accounts, ["view-students", "collect-fees", "see-revenue"] },
        {
            Roles.Admin,
            ["view-students", "edit-questions", "publish-tests", "view-leads", "edit-leads", "collect-fees", "see-revenue", "send-whatsapp", "manage-staff"]
        },
    };

    [Theory]
    [MemberData(nameof(Matrix))]
    public void Each_role_holds_exactly_the_permissions_of_the_react_app(string role, string[] expected)
    {
        var actual = RolePermissions.For(role);

        Assert.Equal(expected.OrderBy(name => name), actual.OrderBy(name => name));
    }

    [Theory]
    [InlineData(Roles.Teacher, Permissions.ManageStaff, false)]
    [InlineData(Roles.Counsellor, Permissions.CollectFees, false)]
    [InlineData(Roles.Accounts, Permissions.EditLeads, false)]
    [InlineData(Roles.Admin, Permissions.ManageStaff, true)]
    [InlineData(Roles.Accounts, Permissions.SeeRevenue, true)]
    [InlineData(Roles.SuperAdmin, Permissions.ManageStaff, true)]
    public void Has_answers_for_one_permission(string role, string permission, bool expected)
    {
        Assert.Equal(expected, RolePermissions.Has(role, permission));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Principal")]
    [InlineData("InstituteAdmin")]
    public void An_unknown_or_missing_role_holds_nothing(string? role)
    {
        Assert.Empty(RolePermissions.For(role));
        Assert.False(RolePermissions.Has(role, Permissions.ViewStudents));
    }

    [Fact]
    public void Every_permission_in_the_list_is_given_to_the_admin()
    {
        foreach (var permission in Permissions.All)
        {
            Assert.True(RolePermissions.Has(Roles.Admin, permission), permission);
        }
    }
}

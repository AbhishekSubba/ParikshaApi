using Pariksha.Domain.Identity;

namespace Pariksha.Domain.Tests;

public sealed class ClientRolesTests
{
    [Theory]
    [InlineData(Roles.SuperAdmin, "superadmin")]
    [InlineData(Roles.Admin, "admin")]
    [InlineData(Roles.Teacher, "teacher")]
    [InlineData(Roles.Counsellor, "counsellor")]
    [InlineData(Roles.Accounts, "accounts")]
    [InlineData(Roles.Student, "student")]
    public void Stored_roles_become_the_names_the_react_app_uses(string stored, string client)
    {
        Assert.Equal(client, ClientRoles.ToClient(stored));
    }

    [Fact]
    public void An_unknown_stored_role_is_a_bug_and_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ClientRoles.ToClient("Principal"));
    }

    [Theory]
    [InlineData("admin", Roles.Admin)]
    [InlineData("teacher", Roles.Teacher)]
    [InlineData("counsellor", Roles.Counsellor)]
    [InlineData("accounts", Roles.Accounts)]
    public void Staff_roles_from_the_client_become_stored_roles(string client, string stored)
    {
        Assert.True(ClientRoles.TryToStaffRole(client, out var role));
        Assert.Equal(stored, role);
    }

    [Theory]
    [InlineData("student")]
    [InlineData("superadmin")]
    [InlineData("Admin")]
    [InlineData("")]
    [InlineData(null)]
    public void Only_the_four_staff_roles_can_be_invited(string? client)
    {
        Assert.False(ClientRoles.TryToStaffRole(client, out _));
    }

    [Theory]
    [InlineData(Roles.Teacher, "Physics", "Teacher · Physics")]
    [InlineData(Roles.Teacher, "", "Teacher")]
    [InlineData(Roles.Teacher, null, "Teacher")]
    [InlineData(Roles.Counsellor, "Pune", "Counsellor")]
    [InlineData(Roles.Admin, "Everything", "Admin")]
    [InlineData(Roles.SuperAdmin, null, "Super admin")]
    [InlineData(Roles.Accounts, "Fees desk", "Accounts")]
    [InlineData(Roles.Student, null, "Student")]
    public void The_label_under_a_name_matches_the_react_demo(string role, string? area, string expected)
    {
        Assert.Equal(expected, ClientRoles.Label(role, area));
    }

    [Fact]
    public void The_staff_list_has_four_roles_and_every_one_converts()
    {
        Assert.Equal(4, ClientRoles.Staff.Count);
        Assert.All(ClientRoles.Staff, client => Assert.True(ClientRoles.TryToStaffRole(client, out var role) && Roles.IsStaff(role)));
    }
}

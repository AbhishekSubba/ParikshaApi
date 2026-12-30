using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Tests;

public sealed class StaffServiceTests
{
    private readonly IStaffRepository _staff = Substitute.For<IStaffRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly StaffService _service;

    public StaffServiceTests()
    {
        SignedInAs(TestData.AdminId, TestData.TenantId);
        _service = new StaffService(
            _staff,
            _currentUser,
            new InviteStaffRequestValidator(),
            new UpdateStaffRequestValidator());
    }

    private void SignedInAs(Guid userId, Guid? tenantId)
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.UserId.Returns(userId);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Role.Returns(Roles.Admin);
    }

    private static InviteStaffRequest Invite(string name = "Priya Sharma", string email = "priya@gmail.com", string role = "teacher", string area = "Chemistry") =>
        new(name, email, role, area);

    // ---- List ----

    [Fact]
    public async Task Listing_without_an_institute_is_refused()
    {
        SignedInAs(TestData.AdminId, null);

        var result = await _service.ListAsync(CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
        await _staff.DidNotReceiveWithAnyArgs().ListAsync(default, default);
    }

    [Fact]
    public async Task The_list_uses_react_role_names_and_marks_the_signed_in_person()
    {
        var me = TestData.Staff(TestData.AdminId, Roles.Admin, "Front office");
        var other = TestData.Staff(Guid.NewGuid(), Roles.Counsellor, "Admissions");
        IReadOnlyList<StaffMember> everyone = [me, other];
        _staff.ListAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(everyone);

        var result = await _service.ListAsync(CancellationToken.None);

        Assert.True(result.IsSuccess);
        var people = result.Value;
        Assert.Equal(2, people.Count);

        var mine = people.Single(person => person.Id == me.Id);
        Assert.True(mine.IsYou);
        Assert.Equal("admin", mine.Role);
        Assert.Equal("Front office", mine.Area);

        var theirs = people.Single(person => person.Id == other.Id);
        Assert.False(theirs.IsYou);
        Assert.Equal("counsellor", theirs.Role);
        Assert.Equal("Rajesh Kulkarni", theirs.Name);
    }

    // ---- Invite ----

    [Fact]
    public async Task Inviting_without_an_institute_is_refused_before_anything_else()
    {
        SignedInAs(TestData.AdminId, null);

        var result = await _service.InviteAsync(Invite(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
        await _staff.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default);
    }

    [Fact]
    public async Task An_invite_stores_the_clean_email_the_gmail_key_and_the_stored_role_name()
    {
        _staff.CreateAsync(TestData.TenantId, Arg.Any<NewStaff>(), Arg.Any<CancellationToken>())
            .Returns(Result<StaffMember>.Success(TestData.Staff()));

        var result = await _service.InviteAsync(
            Invite(name: "  Priya Sharma ", email: " Priya.Sharma+exam@Gmail.com ", role: "teacher", area: " Chemistry "),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _staff.Received(1).CreateAsync(
            TestData.TenantId,
            Arg.Is<NewStaff>(staff =>
                staff.Id != Guid.Empty
                && staff.Email == "priya.sharma+exam@gmail.com"
                && staff.EmailKey == "priyasharma@gmail.com"
                && staff.FullName == "Priya Sharma"
                && staff.Role == Roles.Teacher
                && staff.Area == "Chemistry"),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("admin", Roles.Admin)]
    [InlineData("teacher", Roles.Teacher)]
    [InlineData("counsellor", Roles.Counsellor)]
    [InlineData("accounts", Roles.Accounts)]
    public async Task Every_staff_role_maps_to_its_stored_name(string clientRole, string storedRole)
    {
        _staff.CreateAsync(Arg.Any<Guid>(), Arg.Any<NewStaff>(), Arg.Any<CancellationToken>())
            .Returns(Result<StaffMember>.Success(TestData.Staff()));

        _currentUser.Role.Returns(Roles.SuperAdmin);
        await _service.InviteAsync(Invite(role: clientRole), CancellationToken.None);

        await _staff.Received(1).CreateAsync(TestData.TenantId, Arg.Is<NewStaff>(staff => staff.Role == storedRole), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("student")]
    [InlineData("superadmin")]
    [InlineData("Admin")]
    [InlineData("")]
    public async Task A_role_that_is_not_a_staff_role_is_a_validation_error(string role)
    {
        var result = await _service.InviteAsync(Invite(role: role), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("role", result.Error.Details!.Keys);
        await _staff.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("two words@gmail.com")]
    public async Task A_bad_email_is_a_validation_error(string email)
    {
        var result = await _service.InviteAsync(Invite(email: email), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("email", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task A_missing_name_is_a_validation_error()
    {
        var result = await _service.InviteAsync(Invite(name: "  "), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("name", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task An_email_that_is_already_on_a_list_comes_back_as_a_field_error()
    {
        _staff.CreateAsync(Arg.Any<Guid>(), Arg.Any<NewStaff>(), Arg.Any<CancellationToken>())
            .Returns(Result<StaffMember>.Failure(Errors.EmailTaken));

        var result = await _service.InviteAsync(Invite(), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("email", result.Error.Details!.Keys);
    }

    // ---- Update ----

    private void StaffExists(StaffMember person) =>
        _staff.GetAsync(TestData.TenantId, person.Id, Arg.Any<CancellationToken>()).Returns(person);

    [Fact]
    public async Task Updating_someone_who_is_not_there_returns_staff_not_found()
    {
        _staff.GetAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((StaffMember?)null);

        var result = await _service.UpdateAsync(Guid.NewGuid(), new UpdateStaffRequest("teacher", "Physics"), CancellationToken.None);

        Assert.Equal("STAFF_NOT_FOUND", result.Error.Code);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    [Fact]
    public async Task You_cannot_change_your_own_role()
    {
        StaffExists(TestData.Staff(TestData.AdminId, Roles.Admin, "Front office"));

        var result = await _service.UpdateAsync(TestData.AdminId, new UpdateStaffRequest("teacher", "Front office"), CancellationToken.None);

        Assert.Equal("CANNOT_CHANGE_OWN_ROLE", result.Error.Code);
        await _staff.DidNotReceiveWithAnyArgs().UpdateAsync(default, default, default!, default!, default, default);
    }

    [Fact]
    public async Task You_can_change_your_own_area_when_the_role_stays_the_same()
    {
        var me = TestData.Staff(TestData.AdminId, Roles.Admin, "Front office");
        StaffExists(me);
        _staff.UpdateAsync(TestData.TenantId, TestData.AdminId, Roles.Admin, "Accounts desk", Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Result<StaffMember>.Success(TestData.Staff(TestData.AdminId, Roles.Admin, "Accounts desk")));

        var result = await _service.UpdateAsync(TestData.AdminId, new UpdateStaffRequest("admin", " Accounts desk "), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Accounts desk", result.Value.Area);
        Assert.True(result.Value.IsYou);
    }

    [Fact]
    public async Task An_admin_can_change_someone_elses_role()
    {
        var other = TestData.Staff(Guid.NewGuid(), Roles.Teacher, "Physics");
        StaffExists(other);
        _staff.UpdateAsync(TestData.TenantId, other.Id, Roles.Counsellor, "Admissions", Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Result<StaffMember>.Success(TestData.Staff(other.Id, Roles.Counsellor, "Admissions")));

        var result = await _service.UpdateAsync(other.Id, new UpdateStaffRequest("counsellor", "Admissions"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("counsellor", result.Value.Role);
        Assert.False(result.Value.IsYou);
    }

    [Fact]
    public async Task An_update_with_a_bad_role_never_looks_the_person_up()
    {
        var result = await _service.UpdateAsync(Guid.NewGuid(), new UpdateStaffRequest("student", "Physics"), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        await _staff.DidNotReceiveWithAnyArgs().GetAsync(default, default, default);
    }

    // ---- Remove ----

    [Fact]
    public async Task You_cannot_remove_yourself()
    {
        var result = await _service.RemoveAsync(TestData.AdminId, CancellationToken.None);

        Assert.Equal("CANNOT_REMOVE_SELF", result.Error.Code);
        await _staff.DidNotReceiveWithAnyArgs().RemoveAsync(default, default, default, default);
    }

    [Fact]
    public async Task Removing_someone_else_goes_to_the_repository()
    {
        var someone = Guid.NewGuid();
        _staff.RemoveAsync(TestData.TenantId, someone, Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(Result.Success());

        var result = await _service.RemoveAsync(someone, CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _staff.Received(1).RemoveAsync(TestData.TenantId, someone, Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_repository_refusal_when_removing_is_passed_on()
    {
        _staff.RemoveAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(Result.Failure(Errors.StaffNotFound));

        var result = await _service.RemoveAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal("STAFF_NOT_FOUND", result.Error.Code);
    }

    // ---- Only the SuperAdmin touches admins ----

    [Fact]
    public async Task An_admin_cannot_add_change_or_remove_an_admin()
    {
        var other = TestData.Staff(Guid.NewGuid(), Roles.Admin, "Owner");
        var teacher = TestData.Staff(Guid.NewGuid(), Roles.Teacher);
        StaffExists(other);
        StaffExists(teacher);

        Assert.Equal("ONLY_SUPER_ADMIN", (await _service.InviteAsync(Invite(role: "admin"), CancellationToken.None)).Error.Code);
        Assert.Equal("ONLY_SUPER_ADMIN", (await _service.UpdateAsync(other.Id, new UpdateStaffRequest("teacher", "Physics"), CancellationToken.None)).Error.Code);
        Assert.Equal("ONLY_SUPER_ADMIN", (await _service.UpdateAsync(teacher.Id, new UpdateStaffRequest("admin", "Physics"), CancellationToken.None)).Error.Code);
        Assert.Equal("ONLY_SUPER_ADMIN", (await _service.RemoveAsync(other.Id, CancellationToken.None)).Error.Code);
        await _staff.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default);
        await _staff.DidNotReceiveWithAnyArgs().UpdateAsync(default, default, default!, default!, default, default);
        await _staff.DidNotReceiveWithAnyArgs().RemoveAsync(default, default, default, default);
    }

    [Fact]
    public async Task The_super_admin_can_change_and_remove_an_admin()
    {
        _currentUser.Role.Returns(Roles.SuperAdmin);
        _currentUser.UserId.Returns(Guid.NewGuid());
        var admin = TestData.Staff(Guid.NewGuid(), Roles.Admin, "Owner");
        StaffExists(admin);
        _staff.UpdateAsync(TestData.TenantId, admin.Id, Roles.Teacher, "Physics", Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(Result<StaffMember>.Success(TestData.Staff(admin.Id)));
        _staff.RemoveAsync(TestData.TenantId, admin.Id, Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(Result.Success());

        Assert.True((await _service.UpdateAsync(admin.Id, new UpdateStaffRequest("teacher", "Physics"), CancellationToken.None)).IsSuccess);
        Assert.True((await _service.RemoveAsync(admin.Id, CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task Removing_without_an_institute_is_refused()
    {
        SignedInAs(TestData.AdminId, null);

        var result = await _service.RemoveAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }
}

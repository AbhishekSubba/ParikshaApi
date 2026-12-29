using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;
using static Pariksha.Application.Tests.ContentTestData;

namespace Pariksha.Application.Tests;

public sealed class SubjectAccessTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ITeacherSubjectRepository _teacherSubjects = Substitute.For<ITeacherSubjectRepository>();
    private readonly SubjectAccess _access;

    public SubjectAccessTests()
    {
        _access = new SubjectAccess(_currentUser, _teacherSubjects);
    }

    private void SignedInAs(string role, Guid? userId)
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.UserId.Returns(userId);
        _currentUser.TenantId.Returns(TestData.TenantId);
        _currentUser.Role.Returns(role);
    }

    [Theory]
    [InlineData(Roles.InstituteAdmin)]
    [InlineData(Roles.Counsellor)]
    [InlineData(Roles.Accounts)]
    public async Task Only_a_teacher_can_be_limited_so_everyone_else_has_no_limit(string role)
    {
        SignedInAs(role, TestData.AdminId);

        var allowed = await _access.GetAllowedAsync(TestData.TenantId, CancellationToken.None);

        Assert.Null(allowed);
        await _teacherSubjects.DidNotReceiveWithAnyArgs().GetAllowedAsync(default, default, default);
    }

    [Fact]
    public async Task A_teacher_who_was_not_limited_has_no_limit()
    {
        SignedInAs(Roles.Teacher, TestData.TeacherId);
        _teacherSubjects.GetAllowedAsync(TestData.TenantId, TestData.TeacherId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>?>(null));

        var allowed = await _access.GetAllowedAsync(TestData.TenantId, CancellationToken.None);

        Assert.Null(allowed);
    }

    [Fact]
    public async Task A_limited_teacher_gets_their_subjects()
    {
        SignedInAs(Roles.Teacher, TestData.TeacherId);
        _teacherSubjects.GetAllowedAsync(TestData.TenantId, TestData.TeacherId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>?>(new HashSet<Guid> { PhysicsId }));

        var allowed = await _access.GetAllowedAsync(TestData.TenantId, CancellationToken.None);

        Assert.NotNull(allowed);
        Assert.Equal(new[] { PhysicsId }, allowed.ToArray());
    }

    [Fact]
    public async Task A_teacher_with_no_user_id_has_no_limit_because_there_is_no_one_to_look_up()
    {
        SignedInAs(Roles.Teacher, null);

        var allowed = await _access.GetAllowedAsync(TestData.TenantId, CancellationToken.None);

        Assert.Null(allowed);
    }
}

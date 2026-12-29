using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Content;
using Pariksha.Domain.Identity;
using static Pariksha.Application.Tests.ContentTestData;

namespace Pariksha.Application.Tests;

public sealed class TeacherSubjectServiceTests
{
    private static readonly Guid TeacherStaffId = Guid.Parse("00000000-0000-7000-8000-0000000000d1");

    private readonly ITeacherSubjectRepository _teacherSubjects = Substitute.For<ITeacherSubjectRepository>();
    private readonly IStaffRepository _staff = Substitute.For<IStaffRepository>();
    private readonly ITaxonomyRepository _taxonomy = Substitute.For<ITaxonomyRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly TeacherSubjectService _service;

    public TeacherSubjectServiceTests()
    {
        SignedInAs(TestData.AdminId, TestData.TenantId);

        _staff.GetAsync(TestData.TenantId, TeacherStaffId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<StaffMember?>(TestData.Staff(TeacherStaffId, Roles.Teacher)));
        _taxonomy.ListAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TaxonomyRow>>(TaxonomyRows));

        _service = new TeacherSubjectService(_teacherSubjects, _staff, _taxonomy, _currentUser, new SetTeacherSubjectsRequestValidator());
    }

    private void SignedInAs(Guid userId, Guid? tenantId)
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.UserId.Returns(userId);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Role.Returns(Roles.InstituteAdmin);
    }

    private static TeacherSubjectRecord Subject(Guid id, string family, string name) => new() { SubjectId = id, Family = family, Name = name };

    // ---- Get ----

    [Fact]
    public async Task A_teachers_subjects_are_listed_with_their_exam()
    {
        _teacherSubjects.ListAsync(TestData.TenantId, TeacherStaffId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TeacherSubjectRecord>>([Subject(PhysicsId, "jee", "Physics"), Subject(BiologyId, "neet", "Biology")]));

        var result = await _service.GetAsync(TeacherStaffId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Subjects.Count);
        Assert.Equal(PhysicsId, result.Value.Subjects[0].Id);
        Assert.Equal("jee", result.Value.Subjects[0].Exam);
        Assert.Equal("Physics", result.Value.Subjects[0].Name);
    }

    [Fact]
    public async Task A_teacher_with_no_limit_has_an_empty_list()
    {
        _teacherSubjects.ListAsync(TestData.TenantId, TeacherStaffId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TeacherSubjectRecord>>([]));

        var result = await _service.GetAsync(TeacherStaffId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Subjects);
    }

    [Fact]
    public async Task Someone_who_is_not_on_the_staff_list_is_not_found()
    {
        var result = await _service.GetAsync(Guid.CreateVersion7(), CancellationToken.None);

        Assert.Equal("STAFF_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task Reading_needs_an_institute()
    {
        SignedInAs(TestData.AdminId, null);

        var result = await _service.GetAsync(TeacherStaffId, CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    // ---- Set ----

    [Fact]
    public async Task The_new_list_replaces_the_old_one_and_each_subject_is_kept_once()
    {
        IReadOnlyCollection<Guid>? sent = null;
        _teacherSubjects.ReplaceAsync(TestData.TenantId, TeacherStaffId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                sent = call.ArgAt<IReadOnlyCollection<Guid>>(2);
                return Task.FromResult<IReadOnlyList<TeacherSubjectRecord>>([Subject(PhysicsId, "jee", "Physics"), Subject(MathsId, "jee", "Mathematics")]);
            });

        var result = await _service.SetAsync(TeacherStaffId, new SetTeacherSubjectsRequest([PhysicsId, MathsId, PhysicsId]), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Equal(new[] { PhysicsId, MathsId }, sent!.ToArray());
        Assert.Equal(2, result.Value.Subjects.Count);
    }

    [Fact]
    public async Task An_empty_list_removes_the_limit_without_looking_up_subjects()
    {
        _teacherSubjects.ReplaceAsync(TestData.TenantId, TeacherStaffId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TeacherSubjectRecord>>([]));

        var result = await _service.SetAsync(TeacherStaffId, new SetTeacherSubjectsRequest([]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Subjects);
        await _taxonomy.DidNotReceiveWithAnyArgs().ListAsync(default, default);
    }

    [Fact]
    public async Task A_subject_that_does_not_exist_is_a_problem_with_the_list()
    {
        var result = await _service.SetAsync(TeacherStaffId, new SetTeacherSubjectsRequest([PhysicsId, Guid.CreateVersion7()]), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.True(result.Error.Details!.ContainsKey("subjectIds"));
        await _teacherSubjects.DidNotReceiveWithAnyArgs().ReplaceAsync(default, default, default!, default);
    }

    [Theory]
    [InlineData(Roles.InstituteAdmin)]
    [InlineData(Roles.Counsellor)]
    [InlineData(Roles.Accounts)]
    public async Task Only_a_teacher_can_be_limited_to_some_subjects(string role)
    {
        var otherId = Guid.CreateVersion7();
        _staff.GetAsync(TestData.TenantId, otherId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<StaffMember?>(TestData.Staff(otherId, role)));

        var result = await _service.SetAsync(otherId, new SetTeacherSubjectsRequest([PhysicsId]), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.True(result.Error.Details!.ContainsKey("subjectIds"));
        await _teacherSubjects.DidNotReceiveWithAnyArgs().ReplaceAsync(default, default, default!, default);
    }

    [Fact]
    public async Task Setting_the_list_of_someone_who_is_not_on_the_staff_list_is_not_found()
    {
        var result = await _service.SetAsync(Guid.CreateVersion7(), new SetTeacherSubjectsRequest([PhysicsId]), CancellationToken.None);

        Assert.Equal("STAFF_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task A_missing_list_is_refused()
    {
        var result = await _service.SetAsync(TeacherStaffId, new SetTeacherSubjectsRequest(null!), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.True(result.Error.Details!.ContainsKey("subjectIds"));
    }

    [Fact]
    public async Task An_empty_id_in_the_list_is_refused()
    {
        var result = await _service.SetAsync(TeacherStaffId, new SetTeacherSubjectsRequest([Guid.Empty]), CancellationToken.None);

        Assert.True(result.Error.Details!.ContainsKey("subjectIds"));
    }

    [Fact]
    public async Task A_list_of_more_than_two_hundred_subjects_is_refused()
    {
        var tooMany = Enumerable.Range(0, 201).Select(_ => Guid.CreateVersion7()).ToList();

        var result = await _service.SetAsync(TeacherStaffId, new SetTeacherSubjectsRequest(tooMany), CancellationToken.None);

        Assert.True(result.Error.Details!.ContainsKey("subjectIds"));
    }

    [Fact]
    public async Task Setting_needs_an_institute()
    {
        SignedInAs(TestData.AdminId, null);

        var result = await _service.SetAsync(TeacherStaffId, new SetTeacherSubjectsRequest([]), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }
}

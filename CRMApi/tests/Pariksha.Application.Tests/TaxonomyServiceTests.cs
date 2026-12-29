using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Content;
using Pariksha.Domain.Identity;
using static Pariksha.Application.Tests.ContentTestData;

namespace Pariksha.Application.Tests;

public sealed class TaxonomyServiceTests
{
    private readonly ITaxonomyRepository _taxonomy = Substitute.For<ITaxonomyRepository>();
    private readonly ISubjectAccess _subjectAccess = Substitute.For<ISubjectAccess>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly TaxonomyService _service;

    public TaxonomyServiceTests()
    {
        SignedInAs(TestData.AdminId, TestData.TenantId);

        _subjectAccess.GetAllowedAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>?>(null));
        _taxonomy.ListAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TaxonomyRow>>(TaxonomyRows));

        _service = new TaxonomyService(
            _taxonomy,
            _subjectAccess,
            _currentUser,
            new CreateSubjectRequestValidator(),
            new CreateTopicRequestValidator(),
            new RenameRequestValidator());
    }

    private void SignedInAs(Guid userId, Guid? tenantId)
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.UserId.Returns(userId);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Role.Returns(Roles.InstituteAdmin);
    }

    private void LimitedTo(params Guid[] subjects) =>
        _subjectAccess.GetAllowedAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>?>(new HashSet<Guid>(subjects)));

    private static void AssertInvalid(Result result, string field)
    {
        Assert.True(result.IsFailure);
        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.True(
            result.Error.Details!.ContainsKey(field),
            $"Expected a problem with \"{field}\" but the details were: {string.Join(", ", result.Error.Details.Keys)}");
    }

    // ---- Reading ----

    [Fact]
    public async Task The_list_has_all_five_exams_in_order_with_subjects_and_topic_names()
    {
        var result = await _service.ListAsync(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { "jee", "neet", "upsc", "ssc", "banking" }, result.Value.Select(exam => exam.Exam).ToArray());

        var jee = result.Value[0];
        Assert.Equal(new[] { "Physics", "Mathematics" }, jee.Subjects.Select(subject => subject.Name).ToArray());
        Assert.Equal(new[] { "Laws of Motion", "Gravitation" }, jee.Subjects[0].Topics.ToArray());
        Assert.Equal(new[] { "Biology" }, result.Value[1].Subjects.Select(subject => subject.Name).ToArray());
        Assert.Empty(result.Value[2].Subjects);
    }

    [Fact]
    public async Task The_management_list_adds_the_ids_the_screen_needs()
    {
        var result = await _service.ListForManagementAsync(CancellationToken.None);

        Assert.True(result.IsSuccess);
        var physics = result.Value[0].Subjects[0];
        Assert.Equal(PhysicsId, physics.Id);
        Assert.Equal(new[] { MotionId, GravitationId }, physics.Topics.Select(topic => topic.Id).ToArray());
    }

    [Fact]
    public async Task Both_lists_need_an_institute()
    {
        SignedInAs(TestData.AdminId, null);

        Assert.Equal("TENANT_REQUIRED", (await _service.ListAsync(CancellationToken.None)).Error.Code);
        Assert.Equal("TENANT_REQUIRED", (await _service.ListForManagementAsync(CancellationToken.None)).Error.Code);
    }

    // ---- Subjects ----

    [Fact]
    public async Task A_new_subject_is_saved_with_a_trimmed_name_and_starts_with_no_topics()
    {
        var newId = Guid.CreateVersion7();
        _taxonomy.CreateSubjectAsync(TestData.TenantId, Arg.Any<Guid>(), "neet", "Chemistry", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<SubjectRecord>>(new SubjectRecord { Id = newId, Family = "neet", Name = "Chemistry" }));

        var result = await _service.CreateSubjectAsync(new CreateSubjectRequest("neet", "  Chemistry "), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Equal(newId, result.Value.Id);
        Assert.Equal("Chemistry", result.Value.Name);
        Assert.Empty(result.Value.Topics);
    }

    [Theory]
    [InlineData("cat", "Chemistry", "exam")]
    [InlineData("jee", "", "name")]
    [InlineData("jee", "   ", "name")]
    public async Task A_subject_needs_a_real_exam_and_a_name(string exam, string name, string field)
    {
        var result = await _service.CreateSubjectAsync(new CreateSubjectRequest(exam, name), CancellationToken.None);

        AssertInvalid(result, field);
        await _taxonomy.DidNotReceiveWithAnyArgs().CreateSubjectAsync(default, default, default!, default!, default);
    }

    [Fact]
    public async Task A_subject_name_cannot_be_longer_than_eighty_letters()
    {
        var result = await _service.CreateSubjectAsync(new CreateSubjectRequest("jee", new string('x', QuestionLimits.MaxNameLength + 1)), CancellationToken.None);

        AssertInvalid(result, "name");
    }

    [Fact]
    public async Task A_name_that_is_already_used_is_a_problem_with_the_name()
    {
        _taxonomy.CreateSubjectAsync(TestData.TenantId, Arg.Any<Guid>(), "jee", "Physics", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<SubjectRecord>>(Errors.NameTaken));

        var result = await _service.CreateSubjectAsync(new CreateSubjectRequest("jee", "Physics"), CancellationToken.None);

        AssertInvalid(result, "name");
    }

    [Fact]
    public async Task A_subject_is_renamed_with_a_trimmed_name()
    {
        _taxonomy.RenameSubjectAsync(TestData.TenantId, PhysicsId, "Applied Physics", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var result = await _service.RenameSubjectAsync(PhysicsId, new RenameRequest(" Applied Physics "), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Renaming_to_a_blank_name_is_refused()
    {
        var result = await _service.RenameSubjectAsync(PhysicsId, new RenameRequest(" "), CancellationToken.None);

        AssertInvalid(result, "name");
    }

    [Fact]
    public async Task A_subject_that_is_still_used_cannot_be_removed()
    {
        _taxonomy.RemoveSubjectAsync(TestData.TenantId, PhysicsId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result>(Errors.TaxonomyInUse));

        var result = await _service.RemoveSubjectAsync(PhysicsId, CancellationToken.None);

        Assert.Equal("TAXONOMY_IN_USE", result.Error.Code);
    }

    [Fact]
    public async Task A_subject_that_is_not_used_is_removed()
    {
        _taxonomy.RemoveSubjectAsync(TestData.TenantId, PhysicsId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var result = await _service.RemoveSubjectAsync(PhysicsId, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task A_limited_teacher_cannot_add_rename_or_remove_subjects()
    {
        LimitedTo(PhysicsId);

        var created = await _service.CreateSubjectAsync(new CreateSubjectRequest("jee", "Chemistry"), CancellationToken.None);
        var renamed = await _service.RenameSubjectAsync(PhysicsId, new RenameRequest("Physics 2"), CancellationToken.None);
        var removed = await _service.RemoveSubjectAsync(PhysicsId, CancellationToken.None);

        Assert.Equal("SUBJECT_NOT_ALLOWED", created.Error.Code);
        Assert.Equal("SUBJECT_NOT_ALLOWED", renamed.Error.Code);
        Assert.Equal("SUBJECT_NOT_ALLOWED", removed.Error.Code);
        await _taxonomy.DidNotReceiveWithAnyArgs().CreateSubjectAsync(default, default, default!, default!, default);
        await _taxonomy.DidNotReceiveWithAnyArgs().RenameSubjectAsync(default, default, default!, default);
        await _taxonomy.DidNotReceiveWithAnyArgs().RemoveSubjectAsync(default, default, default);
    }

    [Fact]
    public async Task Subject_changes_need_an_institute()
    {
        SignedInAs(TestData.AdminId, null);

        Assert.Equal("TENANT_REQUIRED", (await _service.CreateSubjectAsync(new CreateSubjectRequest("jee", "Chemistry"), CancellationToken.None)).Error.Code);
        Assert.Equal("TENANT_REQUIRED", (await _service.RenameSubjectAsync(PhysicsId, new RenameRequest("x"), CancellationToken.None)).Error.Code);
        Assert.Equal("TENANT_REQUIRED", (await _service.RemoveSubjectAsync(PhysicsId, CancellationToken.None)).Error.Code);
    }

    // ---- Topics ----

    [Fact]
    public async Task A_new_topic_is_saved_under_its_subject()
    {
        var newId = Guid.CreateVersion7();
        _taxonomy.CreateTopicAsync(TestData.TenantId, Arg.Any<Guid>(), PhysicsId, "Optics", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<TopicRecord>>(new TopicRecord { Id = newId, SubjectId = PhysicsId, Name = "Optics" }));

        var result = await _service.CreateTopicAsync(PhysicsId, new CreateTopicRequest(" Optics "), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Equal(newId, result.Value.Id);
        Assert.Equal("Optics", result.Value.Name);
    }

    [Fact]
    public async Task A_topic_needs_a_name()
    {
        var result = await _service.CreateTopicAsync(PhysicsId, new CreateTopicRequest(""), CancellationToken.None);

        AssertInvalid(result, "name");
    }

    [Fact]
    public async Task A_subject_that_does_not_exist_is_passed_on_from_the_database()
    {
        _taxonomy.CreateTopicAsync(TestData.TenantId, Arg.Any<Guid>(), PhysicsId, "Optics", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<TopicRecord>>(Errors.SubjectNotFound));

        var result = await _service.CreateTopicAsync(PhysicsId, new CreateTopicRequest("Optics"), CancellationToken.None);

        Assert.Equal("SUBJECT_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task A_limited_teacher_may_add_topics_to_their_own_subject_but_not_to_another()
    {
        LimitedTo(PhysicsId);
        _taxonomy.CreateTopicAsync(TestData.TenantId, Arg.Any<Guid>(), PhysicsId, "Optics", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<TopicRecord>>(new TopicRecord { Id = Guid.CreateVersion7(), SubjectId = PhysicsId, Name = "Optics" }));

        var own = await _service.CreateTopicAsync(PhysicsId, new CreateTopicRequest("Optics"), CancellationToken.None);
        var other = await _service.CreateTopicAsync(MathsId, new CreateTopicRequest("Vectors"), CancellationToken.None);

        Assert.True(own.IsSuccess);
        Assert.Equal("SUBJECT_NOT_ALLOWED", other.Error.Code);
    }

    [Fact]
    public async Task A_topic_is_renamed_with_a_trimmed_name()
    {
        _taxonomy.GetSubjectIdOfTopicAsync(TestData.TenantId, MotionId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Guid?>(PhysicsId));
        _taxonomy.RenameTopicAsync(TestData.TenantId, MotionId, "Newton's Laws", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var result = await _service.RenameTopicAsync(MotionId, new RenameRequest("  Newton's Laws "), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
    }

    [Fact]
    public async Task A_topic_that_does_not_exist_is_not_found()
    {
        _taxonomy.GetSubjectIdOfTopicAsync(TestData.TenantId, MotionId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Guid?>(null));

        var renamed = await _service.RenameTopicAsync(MotionId, new RenameRequest("New"), CancellationToken.None);
        var removed = await _service.RemoveTopicAsync(MotionId, CancellationToken.None);

        Assert.Equal("TOPIC_NOT_FOUND", renamed.Error.Code);
        Assert.Equal("TOPIC_NOT_FOUND", removed.Error.Code);
    }

    [Fact]
    public async Task A_limited_teacher_cannot_rename_or_remove_a_topic_of_another_subject()
    {
        LimitedTo(MathsId);
        _taxonomy.GetSubjectIdOfTopicAsync(TestData.TenantId, MotionId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Guid?>(PhysicsId));

        var renamed = await _service.RenameTopicAsync(MotionId, new RenameRequest("New"), CancellationToken.None);
        var removed = await _service.RemoveTopicAsync(MotionId, CancellationToken.None);

        Assert.Equal("SUBJECT_NOT_ALLOWED", renamed.Error.Code);
        Assert.Equal("SUBJECT_NOT_ALLOWED", removed.Error.Code);
        await _taxonomy.DidNotReceiveWithAnyArgs().RenameTopicAsync(default, default, default!, default);
        await _taxonomy.DidNotReceiveWithAnyArgs().RemoveTopicAsync(default, default, default);
    }

    [Fact]
    public async Task A_topic_that_is_still_used_cannot_be_removed()
    {
        _taxonomy.GetSubjectIdOfTopicAsync(TestData.TenantId, MotionId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Guid?>(PhysicsId));
        _taxonomy.RemoveTopicAsync(TestData.TenantId, MotionId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result>(Errors.TaxonomyInUse));

        var result = await _service.RemoveTopicAsync(MotionId, CancellationToken.None);

        Assert.Equal("TAXONOMY_IN_USE", result.Error.Code);
    }

    [Fact]
    public async Task A_topic_that_is_not_used_is_removed()
    {
        _taxonomy.GetSubjectIdOfTopicAsync(TestData.TenantId, MotionId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Guid?>(PhysicsId));
        _taxonomy.RemoveTopicAsync(TestData.TenantId, MotionId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var result = await _service.RemoveTopicAsync(MotionId, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Topic_changes_need_an_institute()
    {
        SignedInAs(TestData.AdminId, null);

        Assert.Equal("TENANT_REQUIRED", (await _service.CreateTopicAsync(PhysicsId, new CreateTopicRequest("x"), CancellationToken.None)).Error.Code);
        Assert.Equal("TENANT_REQUIRED", (await _service.RenameTopicAsync(MotionId, new RenameRequest("x"), CancellationToken.None)).Error.Code);
        Assert.Equal("TENANT_REQUIRED", (await _service.RemoveTopicAsync(MotionId, CancellationToken.None)).Error.Code);
    }
}

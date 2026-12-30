using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Content;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Teaching;

namespace Pariksha.Application.Tests;

public sealed class TeacherApplicationServiceTests
{
    private static readonly byte[] Pdf = "%PDF-1.7 degree"u8.ToArray();
    private static readonly Guid Id = Guid.NewGuid();
    private static readonly Guid Physics = Guid.NewGuid();

    private readonly ITeacherApplicationRepository _applications = Substitute.For<ITeacherApplicationRepository>();
    private readonly ITaxonomyRepository _taxonomy = Substitute.For<ITaxonomyRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly TeacherApplicationService _service;
    private NewTeacherApplication? _sent;

    public TeacherApplicationServiceTests()
    {
        _currentUser.UserId.Returns(TestData.AdminId);
        _currentUser.TenantId.Returns(TestData.TenantId);
        _currentUser.Role.Returns(Roles.Admin);
        _applications.SubmitAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Do<NewTeacherApplication>(sent => _sent = sent), Arg.Any<CancellationToken>()).Returns("ok");
        _applications.DecideAsync(default, default, default, default, default, default!, default, default).ReturnsForAnyArgs("ok");
        _taxonomy.ListAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns([new TaxonomyRow { SubjectId = Physics, SubjectName = "Physics", Family = "jee" }]);
        _service = new TeacherApplicationService(
            _applications, _taxonomy, _currentUser, new FakeClock(), new ApplyAsTeacherRequestValidator(), new RejectTeacherRequestValidator());
    }

    private static ApplyAsTeacherRequest Request => new() { Qualification = " M.Sc. Physics ", Subjects = "Physics", Phone = "+91 98200 11199" };

    private async Task<string?> ProblemWith(ApplyAsTeacherRequest request, byte[] file)
    {
        var result = await _service.ApplyAsync(request, "degree.pdf", file, CancellationToken.None);
        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        await _applications.DidNotReceiveWithAnyArgs().SubmitAsync(default, default, default!, default);
        return Assert.Single(result.Error.Details!.Keys);
    }

    [Fact]
    public async Task An_application_is_stored_with_the_type_the_file_really_has()
    {
        var result = await _service.ApplyAsync(Request, "C:\\docs\\degree.exe", Pdf, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(("M.Sc. Physics", "9820011199", "degree.pdf", "application/pdf"), (_sent!.Qualification, _sent.Phone, _sent.FileName, _sent.ContentType));
        Assert.Equal(Pdf, _sent.Content);
    }

    [Fact]
    public async Task Wrong_files_and_missing_answers_are_refused_before_anything_is_stored()
    {
        Assert.Equal("document", await ProblemWith(Request, []));
        Assert.Equal("document", await ProblemWith(Request, "<html>"u8.ToArray()));
        Assert.Equal("document", await ProblemWith(Request, [.. Pdf, .. new byte[DegreeDocument.MaxBytes]]));
        Assert.Equal("qualification", await ProblemWith(Request with { Qualification = " " }, Pdf));
        Assert.Equal("subjects", await ProblemWith(Request with { Subjects = "" }, Pdf));
        Assert.Equal("phone", await ProblemWith(Request with { Phone = "12345" }, Pdf));
    }

    [Theory]
    [InlineData("already_pending", "APPLICATION_PENDING")]
    [InlineData("not_allowed", "APPLICATION_NOT_ALLOWED")]
    public async Task The_databases_refusal_is_passed_on(string code, string error)
    {
        _applications.SubmitAsync(default, default, default!, default).ReturnsForAnyArgs(code);

        Assert.Equal(error, (await _service.ApplyAsync(Request, "d.pdf", Pdf, CancellationToken.None)).Error.Code);
    }

    [Theory]
    [InlineData(Roles.Teacher)]
    [InlineData(Roles.Counsellor)]
    [InlineData(Roles.Accounts)]
    [InlineData(Roles.Student)]
    [InlineData(Roles.Applicant)]
    [InlineData(Roles.Guest)]
    public async Task Only_admins_see_a_degree_or_decide(string role)
    {
        _currentUser.Role.Returns(role);

        Assert.Equal("FORBIDDEN", (await _service.ListAsync(null, CancellationToken.None)).Error.Code);
        Assert.Equal("FORBIDDEN", (await _service.GetDocumentAsync(Id, CancellationToken.None)).Error.Code);
        Assert.Equal("FORBIDDEN", (await _service.ApproveAsync(Id, new ApproveTeacherRequest(), CancellationToken.None)).Error.Code);
        Assert.Equal("FORBIDDEN", (await _service.RejectAsync(Id, new RejectTeacherRequest { Note = "x" }, CancellationToken.None)).Error.Code);
        Assert.Empty(_applications.ReceivedCalls());
    }

    [Theory]
    [InlineData(Roles.Admin)]
    [InlineData(Roles.SuperAdmin)]
    public async Task An_admin_opens_the_degree_and_approves_with_subjects(string role)
    {
        _currentUser.Role.Returns(role);
        _applications.GetDocumentAsync(TestData.TenantId, Id, Arg.Any<CancellationToken>()).Returns(new DocumentRecord { FileName = "degree.pdf", ContentType = "application/pdf", Content = Pdf });

        Assert.Equal(Pdf, (await _service.GetDocumentAsync(Id, CancellationToken.None)).Value.Bytes);
        Assert.True((await _service.ApproveAsync(Id, new ApproveTeacherRequest { SubjectIds = [Physics, Physics] }, CancellationToken.None)).IsSuccess);
        await _applications.Received(1).DecideAsync(
            TestData.TenantId, TestData.AdminId, Id, true, null, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == Physics), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_subject_that_does_not_exist_and_a_rejection_without_a_reason_are_refused()
    {
        Assert.Equal("VALIDATION_FAILED", (await _service.ApproveAsync(Id, new ApproveTeacherRequest { SubjectIds = [Guid.NewGuid()] }, CancellationToken.None)).Error.Code);
        Assert.Equal("VALIDATION_FAILED", (await _service.RejectAsync(Id, new RejectTeacherRequest { Note = " " }, CancellationToken.None)).Error.Code);
        await _applications.DidNotReceiveWithAnyArgs().DecideAsync(default, default, default, default, default, default!, default, default);
    }

    [Fact]
    public async Task Someone_who_never_applied_has_no_application()
    {
        Assert.Equal("none", (await _service.GetMineAsync(CancellationToken.None)).Value.Status);
    }
}

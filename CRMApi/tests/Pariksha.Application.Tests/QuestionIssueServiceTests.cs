using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Results;
using static Pariksha.Application.Tests.ResultsTestData;

namespace Pariksha.Application.Tests;

public sealed class QuestionIssueServiceTests
{
    private static readonly Guid IssueId = Guid.Parse("00000000-0000-7000-8000-000000000bb1");

    private readonly IResultRepository _results = Substitute.For<IResultRepository>();
    private readonly ISubjectAccess _subjectAccess = Substitute.For<ISubjectAccess>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FakeClock _clock = new();
    private readonly QuestionIssueService _service;

    public QuestionIssueServiceTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.TenantId.Returns(TestData.TenantId);
        _currentUser.UserId.Returns(TestData.TeacherId);
        _subjectAccess.GetAllowedAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlySet<Guid>?>(null));

        _service = new QuestionIssueService(_results, _subjectAccess, _currentUser, _clock, new QuestionIssueQueryValidator());
    }

    private static QuestionIssueRecord Issue(long total = 1) => new()
    {
        Id = IssueId,
        QuestionId = QuestionOne,
        QuestionNo = 10482,
        StemPreview = "A block slides down a rough incline",
        Subject = "Physics",
        Topic = "Friction",
        TestName = "Full Test 07",
        Category = "wrong-key",
        Note = "The answer should be C",
        StudentName = "Sana Sheikh",
        Status = "open",
        CreatedAt = new DateTimeOffset(2026, 12, 5, 8, 0, 0, TimeSpan.Zero),
        TotalCount = total,
    };

    private void TheDatabaseHas(params QuestionIssueRecord[] rows) =>
        _results.GetIssuesAsync(TestData.TenantId, Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<QuestionIssueRecord>>(rows));

    [Fact]
    public async Task A_report_is_listed_with_the_code_of_its_question()
    {
        TheDatabaseHas(Issue(total: 41));

        var result = await _service.ListAsync(new QuestionIssueQuery { Page = 2, PageSize = 20 }, CancellationToken.None);

        var page = result.Value;
        Assert.Equal(41, page.Total);
        Assert.Equal(2, page.Page);
        var item = Assert.Single(page.Items);
        Assert.Equal("Q-10482", item.QuestionCode);
        Assert.Equal("Sana Sheikh", item.StudentName);

        // Page 2 of 20 starts at row 20.
        await _results.Received(1).GetIssuesAsync(TestData.TenantId, Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), 20, 20, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Both_statuses_are_listed_when_none_or_all_is_asked_for()
    {
        TheDatabaseHas();

        await _service.ListAsync(new QuestionIssueQuery { Status = "all", Category = "all" }, CancellationToken.None);
        await _service.ListAsync(new QuestionIssueQuery(), CancellationToken.None);

        await _results.Received(2).GetIssuesAsync(TestData.TenantId, Arg.Is<string?>(status => status == null), Arg.Is<string?>(category => category == null), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Is<int>(offset => offset == 0), ResultLimits.IssuePageSize, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_teacher_limited_to_some_subjects_reads_only_those()
    {
        var physics = Guid.Parse("00000000-0000-7000-8000-000000000ccc");
        _subjectAccess.GetAllowedAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>?>(new HashSet<Guid> { physics }));
        TheDatabaseHas();

        await _service.ListAsync(new QuestionIssueQuery { Status = "open" }, CancellationToken.None);

        await _results.Received(1).GetIssuesAsync(
            TestData.TenantId, "open", Arg.Any<string?>(), Arg.Is<IReadOnlyCollection<Guid>?>(ids => ids != null && ids.SequenceEqual(new[] { physics })), Arg.Is<int>(offset => offset == 0), ResultLimits.IssuePageSize, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("pending", null, null)]
    [InlineData(null, 0, null)]
    [InlineData(null, null, 101)]
    public async Task A_bad_query_is_refused(string? status, int? page, int? pageSize)
    {
        var result = await _service.ListAsync(new QuestionIssueQuery { Status = status, Page = page, PageSize = pageSize }, CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public async Task One_kind_of_report_can_be_asked_for()
    {
        TheDatabaseHas(Issue());

        var result = await _service.ListAsync(new QuestionIssueQuery { Status = "open", Category = "wrong-key" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _results.Received(1).GetIssuesAsync(TestData.TenantId, "open", "wrong-key", Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_kind_of_report_is_refused()
    {
        var result = await _service.ListAsync(new QuestionIssueQuery { Category = "rude" }, CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public async Task Resolving_a_report_marks_it_and_a_missing_one_is_not_found()
    {
        _results.ResolveIssueAsync(TestData.TenantId, IssueId, TestData.TeacherId, Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("ok"));
        var gone = Guid.Parse("00000000-0000-7000-8000-000000000bb2");
        _results.ResolveIssueAsync(TestData.TenantId, gone, TestData.TeacherId, Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("not_found"));

        var resolved = await _service.ResolveAsync(IssueId, CancellationToken.None);
        var missing = await _service.ResolveAsync(gone, CancellationToken.None);

        Assert.True(resolved.IsSuccess);
        Assert.Equal(Errors.IssueNotFound.Code, missing.Error.Code);
    }
}

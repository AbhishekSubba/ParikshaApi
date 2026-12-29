using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;

namespace Pariksha.Application.Tests;

public sealed class FollowUpServiceTests
{
    private const string Actor = "Rajesh Kulkarni";
    private static readonly TimeSpan India = TimeSpan.FromMinutes(330);

    private readonly ILeadRepository _leads = Substitute.For<ILeadRepository>();
    private readonly IAccountRepository _accounts = CrmTestData.Accounts();
    private readonly FakeClock _clock = new();

    private FollowUpService Service(bool withTenant = true) => new(
        _leads,
        _accounts,
        CrmTestData.SignedIn(TestData.AdminId, withTenant ? TestData.TenantId : null),
        _clock,
        new ScheduleFollowUpRequestValidator());

    private static FollowUpRecord At(int month, int day, int hour, int minute = 0) =>
        CrmTestData.FollowUp(new DateTimeOffset(2026, month, day, hour, minute, 0, India));

    private void BoardHas(IReadOnlyList<FollowUpRecord> week, IReadOnlyList<FollowUpRecord> attention)
    {
        _leads.ListFollowUpsAsync(TestData.TenantId, Arg.Is<FollowUpFilter>(filter => !filter.OpenOnly), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(week));
        _leads.ListFollowUpsAsync(TestData.TenantId, Arg.Is<FollowUpFilter>(filter => filter.OpenOnly), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(attention));
    }

    // ---- The board ----

    [Fact]
    public async Task Reading_the_board_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).GetBoardAsync(new FollowUpQuery(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task The_week_runs_from_monday_to_sunday_around_today()
    {
        BoardHas([], []);

        var result = await Service().GetBoardAsync(new FollowUpQuery(), CancellationToken.None);

        // The clock reads Saturday 5 December 2026 in India.
        Assert.Equal(new DateOnly(2026, 11, 30), result.Value.WeekStart);
        Assert.Equal(new DateOnly(2026, 12, 6), result.Value.WeekEnd);
        await _leads.Received(1).ListFollowUpsAsync(
            TestData.TenantId,
            Arg.Is<FollowUpFilter>(filter =>
                !filter.OpenOnly
                && filter.From == new DateTimeOffset(2026, 11, 30, 0, 0, 0, India)
                && filter.To == new DateTimeOffset(2026, 12, 7, 0, 0, 0, India)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Any_day_of_a_week_opens_that_week()
    {
        BoardHas([], []);

        var result = await Service().GetBoardAsync(new FollowUpQuery { WeekStart = new DateOnly(2026, 12, 16) }, CancellationToken.None);

        Assert.Equal(new DateOnly(2026, 12, 14), result.Value.WeekStart);
        Assert.Equal(new DateOnly(2026, 12, 20), result.Value.WeekEnd);
    }

    [Fact]
    public async Task What_needs_attention_is_overdue_first_and_then_today_each_oldest_first()
    {
        var overdueOlder = At(12, 1, 10);
        var overdueNewer = At(12, 3, 10);
        var todayEarly = At(12, 5, 9);
        var todayLate = At(12, 5, 11);
        BoardHas([todayLate, overdueNewer], [todayLate, overdueNewer, todayEarly, overdueOlder]);

        var result = await Service().GetBoardAsync(new FollowUpQuery(), CancellationToken.None);

        Assert.Equal(
            new[] { overdueOlder.Id, overdueNewer.Id, todayEarly.Id, todayLate.Id },
            result.Value.Attention.Select(item => item.Id).ToArray());
        Assert.Equal(2, result.Value.Counts.Overdue);
        Assert.Equal(2, result.Value.Counts.DueToday);
        Assert.Equal(2, result.Value.Counts.ThisWeek);
    }

    [Fact]
    public async Task A_follow_up_at_one_minute_past_midnight_belongs_to_today_not_to_yesterday()
    {
        var justAfterMidnight = At(12, 5, 0, 1);
        var justBeforeMidnight = At(12, 4, 23, 59);
        BoardHas([], [justAfterMidnight, justBeforeMidnight]);

        var result = await Service().GetBoardAsync(new FollowUpQuery(), CancellationToken.None);

        Assert.Equal(1, result.Value.Counts.Overdue);
        Assert.Equal(1, result.Value.Counts.DueToday);
        Assert.Equal(justBeforeMidnight.Id, result.Value.Attention[0].Id);
    }

    [Fact]
    public async Task The_week_is_shown_in_time_order()
    {
        var first = At(12, 1, 9);
        var second = At(12, 2, 9);
        var third = At(12, 4, 9);
        BoardHas([third, first, second], []);

        var result = await Service().GetBoardAsync(new FollowUpQuery(), CancellationToken.None);

        Assert.Equal(new[] { first.Id, second.Id, third.Id }, result.Value.Week.Select(item => item.Id).ToArray());
    }

    [Fact]
    public async Task The_attention_list_asks_only_for_open_follow_ups_due_before_the_end_of_today()
    {
        var counsellor = Guid.NewGuid();
        BoardHas([], []);

        await Service().GetBoardAsync(new FollowUpQuery { CounsellorId = counsellor }, CancellationToken.None);

        await _leads.Received(1).ListFollowUpsAsync(
            TestData.TenantId,
            Arg.Is<FollowUpFilter>(filter =>
                filter.OpenOnly && filter.DueBefore == CrmTestData.EndOfToday && filter.CounsellorId == counsellor),
            Arg.Any<CancellationToken>());
    }

    // ---- Scheduling ----

    [Fact]
    public async Task A_follow_up_without_a_known_kind_is_refused()
    {
        var result = await Service().ScheduleAsync(
            CrmTestData.LeadId,
            new ScheduleFollowUpRequest { Kind = "sms", DueAt = "2026-12-07T10:30" },
            CancellationToken.None);

        Assert.Contains("kind", result.Error.Details!.Keys);
        await _leads.DidNotReceiveWithAnyArgs().ScheduleFollowUpAsync(default, default, default, default!, default!, default, default!, default);
    }

    [Fact]
    public async Task A_follow_up_for_a_time_that_has_passed_is_refused()
    {
        var result = await Service().ScheduleAsync(
            CrmTestData.LeadId,
            new ScheduleFollowUpRequest { Kind = "call", DueAt = "2026-12-05T10:00" },
            CancellationToken.None);

        Assert.Contains("dueAt", result.Error.Details!.Keys);
        await _leads.DidNotReceiveWithAnyArgs().ScheduleFollowUpAsync(default, default, default, default!, default!, default, default!, default);
    }

    [Fact]
    public async Task A_time_typed_in_india_is_stored_as_that_moment()
    {
        var id = Guid.NewGuid();
        var dueAt = new DateTimeOffset(2026, 12, 7, 10, 30, 0, India);
        _leads.ScheduleFollowUpAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, "call", dueAt, "Ask about the demo", CancellationToken.None)
            .Returns(new FollowUpScheduleRecord { Code = "ok", Id = id });
        _leads.ListFollowUpsAsync(TestData.TenantId, Arg.Is<FollowUpFilter>(filter => filter.Id == id), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<FollowUpRecord>>([CrmTestData.FollowUp(dueAt, id: id)]));

        var result = await Service().ScheduleAsync(
            CrmTestData.LeadId,
            new ScheduleFollowUpRequest { Kind = "call", DueAt = "2026-12-07T10:30", Note = "  Ask about the demo " },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(id, result.Value.Id);
        Assert.Equal(dueAt, result.Value.DueAt);
        Assert.False(result.Value.Done);
    }

    [Fact]
    public async Task A_follow_up_without_a_note_is_saved_with_an_empty_one()
    {
        var id = Guid.NewGuid();
        var dueAt = new DateTimeOffset(2026, 12, 7, 10, 30, 0, India);
        _leads.ScheduleFollowUpAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, "visit", dueAt, string.Empty, CancellationToken.None)
            .Returns(new FollowUpScheduleRecord { Code = "ok", Id = id });
        _leads.ListFollowUpsAsync(TestData.TenantId, Arg.Is<FollowUpFilter>(filter => filter.Id == id), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<FollowUpRecord>>([CrmTestData.FollowUp(dueAt, id: id)]));

        var result = await Service().ScheduleAsync(
            CrmTestData.LeadId,
            new ScheduleFollowUpRequest { Kind = "visit", DueAt = "2026-12-07T10:30" },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData("lead_not_found", "LEAD_NOT_FOUND")]
    [InlineData("lead_closed", "LEAD_CLOSED")]
    public async Task A_follow_up_on_a_missing_or_closed_lead_says_so(string code, string error)
    {
        var dueAt = new DateTimeOffset(2026, 12, 7, 10, 30, 0, India);
        _leads.ScheduleFollowUpAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, "call", dueAt, string.Empty, CancellationToken.None)
            .Returns(new FollowUpScheduleRecord { Code = code });

        var result = await Service().ScheduleAsync(
            CrmTestData.LeadId,
            new ScheduleFollowUpRequest { Kind = "call", DueAt = "2026-12-07T10:30" },
            CancellationToken.None);

        Assert.Equal(error, result.Error.Code);
    }

    // ---- Marking one done ----

    [Fact]
    public async Task Marking_a_follow_up_done_returns_it_as_it_is_now()
    {
        var id = Guid.NewGuid();
        var done = CrmTestData.FollowUp(new DateTimeOffset(2026, 12, 5, 11, 0, 0, India), done: true, id: id);
        _leads.CompleteFollowUpAsync(TestData.TenantId, id, TestData.AdminId, Actor, CancellationToken.None).Returns(true);
        _leads.ListFollowUpsAsync(TestData.TenantId, Arg.Is<FollowUpFilter>(filter => filter.Id == id), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<FollowUpRecord>>([done]));

        var result = await Service().CompleteAsync(id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.Done);
    }

    [Fact]
    public async Task A_follow_up_that_does_not_exist_is_not_found()
    {
        var id = Guid.NewGuid();
        _leads.CompleteFollowUpAsync(TestData.TenantId, id, TestData.AdminId, Actor, CancellationToken.None).Returns(false);

        var result = await Service().CompleteAsync(id, CancellationToken.None);

        Assert.Equal("FOLLOW_UP_NOT_FOUND", result.Error.Code);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        await _leads.DidNotReceiveWithAnyArgs().ListFollowUpsAsync(default, default!, default);
    }
}

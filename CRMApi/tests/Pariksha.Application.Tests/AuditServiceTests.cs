using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Auditing;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Tests;

public sealed class AuditServiceTests
{
    private static readonly Guid RecordId = Guid.Parse("00000000-0000-7000-8000-000000000a01");

    private readonly IAuditRepository _repository = Substitute.For<IAuditRepository>();
    private readonly FakeClock _clock = new();

    private AuditService Service(ICurrentUser user) =>
        new(_repository, user, _clock, new AuditQueryValidator(), NullLogger<AuditService>.Instance);

    private static AuditedRequest Request(
        string method = "POST",
        int status = 201,
        string controller = "AdminStaff",
        string action = "Create",
        Guid? entityId = null,
        string? ip = "203.0.113.7") =>
        new(method, "api/v1/admin/staff", status, controller, action, entityId, new ClientInfo(ip, "Mozilla/5.0"));

    private static ICurrentUser Admin() => CrmTestData.SignedIn(TestData.AdminId, TestData.TenantId, Roles.InstituteAdmin);

    private static AuditRecord Row(long total = 1) => new()
    {
        Total = total,
        Id = Guid.NewGuid(),
        CreatedAt = new DateTimeOffset(2026, 12, 5, 9, 0, 0, TimeSpan.Zero),
        ActorId = TestData.AdminId,
        ActorName = "Kota Owner",
        ActorRole = Roles.InstituteAdmin,
        Action = "admin-staff.create",
        EntityType = "admin-staff",
        Method = "POST",
        Path = "api/v1/admin/staff",
        StatusCode = 201,
        Ip = "203.0.113.7",
    };

    // ---- Recording ----

    [Fact]
    public async Task A_staff_action_is_written_with_who_what_and_where()
    {
        await Service(Admin()).RecordAsync(Request(entityId: RecordId), CancellationToken.None);

        await _repository.Received(1).RecordAsync(
            Arg.Is<AuditEntry>(entry =>
                entry.TenantId == TestData.TenantId
                && entry.ActorId == TestData.AdminId
                && entry.ActorRole == Roles.InstituteAdmin
                && entry.Action == "admin-staff.create"
                && entry.EntityType == "admin-staff"
                && entry.EntityId == RecordId
                && entry.Method == "POST"
                && entry.Path == "api/v1/admin/staff"
                && entry.StatusCode == 201
                && entry.Ip == "203.0.113.7"
                && entry.UserAgent == "Mozilla/5.0"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_method_is_written_in_upper_case()
    {
        await Service(Admin()).RecordAsync(Request(method: "put", status: 200), CancellationToken.None);

        await _repository.Received(1).RecordAsync(Arg.Is<AuditEntry>(entry => entry.Method == "PUT"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_platform_owner_is_written_without_an_institute()
    {
        var owner = CrmTestData.SignedIn(Guid.NewGuid(), null, Roles.SuperAdmin);

        await Service(owner).RecordAsync(Request(controller: "PlatformTenants"), CancellationToken.None);

        await _repository.Received(1).RecordAsync(
            Arg.Is<AuditEntry>(entry => entry.TenantId == null && entry.ActorRole == Roles.SuperAdmin && entry.Action == "platform-tenants.create"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_student_is_not_written_down()
    {
        var student = CrmTestData.SignedIn(Guid.NewGuid(), TestData.TenantId, Roles.Student);

        await Service(student).RecordAsync(Request(controller: "Attempts", action: "Save"), CancellationToken.None);

        await _repository.DidNotReceiveWithAnyArgs().RecordAsync(default!, default);
    }

    [Fact]
    public async Task An_anonymous_request_is_not_written_down()
    {
        var anonymous = Substitute.For<ICurrentUser>();
        anonymous.IsAuthenticated.Returns(false);

        await Service(anonymous).RecordAsync(Request(), CancellationToken.None);

        await _repository.DidNotReceiveWithAnyArgs().RecordAsync(default!, default);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(403)]
    [InlineData(409)]
    [InlineData(422)]
    [InlineData(500)]
    public async Task A_request_that_failed_is_not_written_down(int status)
    {
        await Service(Admin()).RecordAsync(Request(status: status), CancellationToken.None);

        await _repository.DidNotReceiveWithAnyArgs().RecordAsync(default!, default);
    }

    [Fact]
    public async Task A_plain_read_is_not_written_down_but_an_export_is()
    {
        await Service(Admin()).RecordAsync(Request(method: "GET", status: 200, controller: "AdminStudents", action: "List"), CancellationToken.None);
        await _repository.DidNotReceiveWithAnyArgs().RecordAsync(default!, default);

        await Service(Admin()).RecordAsync(Request(method: "GET", status: 200, controller: "AdminStudents", action: "Export"), CancellationToken.None);
        await _repository.Received(1).RecordAsync(Arg.Is<AuditEntry>(entry => entry.Action == "admin-students.export"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Staff_without_an_institute_are_not_written_down()
    {
        var odd = CrmTestData.SignedIn(Guid.NewGuid(), null, Roles.InstituteAdmin);

        await Service(odd).RecordAsync(Request(), CancellationToken.None);

        await _repository.DidNotReceiveWithAnyArgs().RecordAsync(default!, default);
    }

    [Fact]
    public async Task A_problem_with_the_log_never_reaches_the_person()
    {
        _repository.RecordAsync(Arg.Any<AuditEntry>(), Arg.Any<CancellationToken>()).Returns(Task.FromException(new InvalidOperationException("database is down")));

        var exception = await Record.ExceptionAsync(() => Service(Admin()).RecordAsync(Request(), CancellationToken.None));

        Assert.Null(exception);
    }

    // ---- Reading ----

    [Fact]
    public async Task The_institutes_log_is_read_for_that_institute_with_a_page()
    {
        _repository.ListAsync(TestData.TenantId, Arg.Any<AuditFilter>(), Arg.Any<CancellationToken>())
            .Returns(new[] { Row(41), Row(41) });

        var result = await Service(Admin()).ListAsync(new AuditQuery { Page = 2, PageSize = 2 }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(41, result.Value.Total);
        Assert.Equal(2, result.Value.Page);
        Assert.Equal(2, result.Value.PageSize);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.Equal("admin-staff.create", result.Value.Items[0].Action);
        Assert.Equal("Kota Owner", result.Value.Items[0].ActorName);
        await _repository.Received(1).ListAsync(
            TestData.TenantId,
            Arg.Is<AuditFilter>(filter => filter.Offset == 2 && filter.Limit == 2),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_empty_log_is_an_empty_page()
    {
        _repository.ListAsync(Arg.Any<Guid?>(), Arg.Any<AuditFilter>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<AuditRecord>());

        var result = await Service(Admin()).ListAsync(new AuditQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.Equal(0, result.Value.Total);
        Assert.Equal(1, result.Value.Page);
        Assert.Equal(Paging.DefaultPageSize, result.Value.PageSize);
    }

    [Fact]
    public async Task The_days_are_Indian_days_and_the_last_day_is_included()
    {
        _repository.ListAsync(Arg.Any<Guid?>(), Arg.Any<AuditFilter>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<AuditRecord>());

        await Service(Admin()).ListAsync(
            new AuditQuery { From = new DateOnly(2026, 12, 1), To = new DateOnly(2026, 12, 5), Action = "  admin-staff ", EntityType = "  " },
            CancellationToken.None);

        await _repository.Received(1).ListAsync(
            TestData.TenantId,
            Arg.Is<AuditFilter>(filter =>
                filter.From == new DateTimeOffset(2026, 12, 1, 0, 0, 0, IndiaTime.Offset)
                && filter.To == new DateTimeOffset(2026, 12, 6, 0, 0, 0, IndiaTime.Offset)
                && filter.Action == "admin-staff"
                && filter.EntityType == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_platform_owner_reads_the_platforms_own_log()
    {
        var owner = CrmTestData.SignedIn(Guid.NewGuid(), null, Roles.SuperAdmin);
        _repository.ListAsync(Arg.Any<Guid?>(), Arg.Any<AuditFilter>(), Arg.Any<CancellationToken>()).Returns(new[] { Row() });

        var result = await Service(owner).ListAsync(new AuditQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _repository.Received(1).ListAsync(Arg.Is<Guid?>(tenant => tenant == null), Arg.Any<AuditFilter>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Staff_without_an_institute_cannot_read_the_log()
    {
        var odd = CrmTestData.SignedIn(Guid.NewGuid(), null, Roles.InstituteAdmin);

        var result = await Service(odd).ListAsync(new AuditQuery(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(Errors.TenantRequired.Code, result.Error.Code);
    }

    [Fact]
    public async Task A_last_day_before_the_first_day_is_refused()
    {
        var result = await Service(Admin()).ListAsync(
            new AuditQuery { From = new DateOnly(2026, 12, 5), To = new DateOnly(2026, 12, 1) },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("to", result.Error.Details!.Keys);
        await _repository.DidNotReceiveWithAnyArgs().ListAsync(default, default!, default);
    }

    // ---- Cleanup ----

    [Fact]
    public async Task Cleanup_with_zero_days_keeps_every_row()
    {
        var deleted = await Service(Admin()).CleanupAsync(0, CancellationToken.None);

        Assert.Equal(0, deleted);
        await _repository.DidNotReceiveWithAnyArgs().CleanupAsync(default, default, default);
    }

    [Fact]
    public async Task Cleanup_deletes_rows_older_than_the_retention()
    {
        _repository.CleanupAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(120);

        var deleted = await Service(Admin()).CleanupAsync(730, CancellationToken.None);

        Assert.Equal(120, deleted);
        await _repository.Received(1).CleanupAsync(_clock.UtcNow.AddDays(-730), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cleanup_goes_on_while_a_whole_batch_was_deleted_and_stops_at_a_short_one()
    {
        _repository.CleanupAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<int>(1), call => call.ArgAt<int>(1), call => 7);

        var deleted = await Service(Admin()).CleanupAsync(365, CancellationToken.None);

        Assert.Equal(5000 + 5000 + 7, deleted);
        await _repository.Received(3).CleanupAsync(Arg.Any<DateTimeOffset>(), 5000, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task One_cleanup_never_runs_for_ever()
    {
        _repository.CleanupAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(call => call.ArgAt<int>(1));

        var deleted = await Service(Admin()).CleanupAsync(365, CancellationToken.None);

        Assert.Equal(20 * 5000, deleted);
        await _repository.Received(20).CleanupAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }
}

public sealed class AuditQueryValidatorTests
{
    private static bool Fails(AuditQuery query, string property) =>
        new AuditQueryValidator().Validate(query).Errors.Any(failure => failure.PropertyName == property);

    [Fact]
    public void An_empty_query_passes()
    {
        Assert.True(new AuditQueryValidator().Validate(new AuditQuery()).IsValid);
    }

    [Fact]
    public void A_period_may_be_one_day()
    {
        var day = new DateOnly(2026, 12, 5);

        Assert.True(new AuditQueryValidator().Validate(new AuditQuery { From = day, To = day }).IsValid);
    }

    [Fact]
    public void The_last_day_cannot_be_before_the_first_day()
    {
        Assert.True(Fails(new AuditQuery { From = new DateOnly(2026, 12, 5), To = new DateOnly(2026, 12, 4) }, "To"));
    }

    [Fact]
    public void Days_outside_this_century_are_refused()
    {
        Assert.True(Fails(new AuditQuery { From = new DateOnly(1999, 12, 31) }, "From"));
        Assert.True(Fails(new AuditQuery { To = new DateOnly(9999, 12, 31) }, "To"));
    }

    [Fact]
    public void Long_filters_are_refused()
    {
        Assert.True(Fails(new AuditQuery { Action = new string('a', 121) }, "Action"));
        Assert.True(Fails(new AuditQuery { EntityType = new string('b', 81) }, "EntityType"));
        Assert.False(Fails(new AuditQuery { Action = new string('a', 120), EntityType = new string('b', 80) }, "Action"));
    }
}

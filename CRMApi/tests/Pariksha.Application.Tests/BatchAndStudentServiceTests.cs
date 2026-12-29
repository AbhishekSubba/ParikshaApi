using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Catalog;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Tests;

public sealed class BatchServiceTests
{
    private readonly IBatchRepository _batches = Substitute.For<IBatchRepository>();
    private readonly ISubscriptionRepository _subscriptions = Substitute.For<ISubscriptionRepository>();
    private readonly FakeClock _clock = new();

    private BatchService Service(bool withTenant = true) => new(
        _batches,
        _subscriptions,
        CrmTestData.SignedIn(TestData.AdminId, withTenant ? TestData.TenantId : null, Roles.InstituteAdmin),
        _clock,
        new CreateBatchRequestValidator(),
        new AddStudentsToBatchRequestValidator());

    private static BatchRecord Batch(int seats = 60, int filled = 10) => new()
    {
        Id = CrmTestData.BatchId,
        Name = "JEE 2027 · Nagpur",
        Family = "jee",
        Schedule = "Mon to Sat, 7:00 am to 1:00 pm",
        TeacherName = "Rajesh Kulkarni",
        Seats = seats,
        SeatsFilled = filled,
        FeePerStudent = 108000m,
        StartsOn = new DateOnly(2027, 4, 1),
    };

    private static CreateBatchRequest NewBatch() => new()
    {
        Name = "  JEE 2027 · Nagpur ",
        Exam = " JEE ",
        Schedule = "Mon to Sat, 7:00 am to 1:00 pm",
        TeacherName = "Rajesh Kulkarni",
        StartsOn = new DateOnly(2027, 4, 1),
        Seats = 60,
        FeePerStudent = 108000m,
    };

    // ---- Reading ----

    [Fact]
    public async Task Listing_batches_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).ListAsync(CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task The_list_counts_the_students_in_every_batch()
    {
        IReadOnlyList<BatchRecord> batches = [Batch(60, 10), Batch(40, 25)];
        _batches.ListAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(batches);

        var result = await Service().ListAsync(CancellationToken.None);

        Assert.Equal(2, result.Value.Items.Count);
        Assert.Equal(35, result.Value.TotalStudents);
        Assert.Equal("jee", result.Value.Items[0].Exam);
    }

    [Fact]
    public async Task A_batch_that_does_not_exist_is_not_found()
    {
        _batches.GetAsync(TestData.TenantId, CrmTestData.BatchId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<BatchRecord?>(null));

        var result = await Service().GetAsync(CrmTestData.BatchId, CancellationToken.None);

        Assert.Equal("BATCH_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task A_batch_comes_with_its_series_and_its_newest_students()
    {
        _batches.GetAsync(TestData.TenantId, CrmTestData.BatchId, Arg.Any<CancellationToken>()).Returns(Batch());
        _batches.ListSeriesAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<BatchSeriesRecord>>(
                [new BatchSeriesRecord { BatchId = CrmTestData.BatchId, SeriesId = CrmTestData.SeriesId, Name = "JEE Main 2027" }]));
        _batches.ListRecentStudentsAsync(TestData.TenantId, CrmTestData.BatchId, 8, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<BatchStudentRecord>>(
                [new BatchStudentRecord { Id = CrmTestData.StudentId, FullName = "Ananya Iyer", JoinedOn = new DateOnly(2026, 12, 1) }]));

        var result = await Service().GetAsync(CrmTestData.BatchId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("JEE Main 2027", Assert.Single(result.Value.Series).Name);
        Assert.Equal("Ananya Iyer", Assert.Single(result.Value.RecentStudents).Name);
    }

    // ---- Creating ----

    [Fact]
    public async Task A_batch_is_cleaned_before_it_is_saved_and_read_back()
    {
        BatchWrite? written = null;
        _batches.CreateAsync(TestData.TenantId, TestData.AdminId, Arg.Do<BatchWrite>(write => written = write), Arg.Any<CancellationToken>()).Returns("ok");
        _batches.GetAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Batch());
        var series = Guid.NewGuid();

        var result = await Service().CreateAsync(NewBatch() with { SeriesIds = [series, series] }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(written);
        Assert.Equal("JEE 2027 · Nagpur", written.Name);
        Assert.Equal("jee", written.Family);
        Assert.Equal(60, written.Seats);
        Assert.Equal(108000m, written.FeePerStudent);
        Assert.Equal(new DateOnly(2027, 4, 1), written.StartsOn);
        Assert.Equal(new[] { series }, written.SeriesIds);
    }

    [Fact]
    public async Task A_batch_that_fails_the_form_rules_is_not_saved()
    {
        var result = await Service().CreateAsync(NewBatch() with { Seats = 0 }, CancellationToken.None);

        Assert.Contains("seats", result.Error.Details!.Keys);
        await _batches.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default);
    }

    [Theory]
    [InlineData("duplicate_name", "name")]
    [InlineData("series_not_found", "seriesIds")]
    public async Task A_batch_the_database_turns_down_is_shown_on_its_field(string code, string field)
    {
        _batches.CreateAsync(TestData.TenantId, TestData.AdminId, Arg.Any<BatchWrite>(), Arg.Any<CancellationToken>()).Returns(code);

        var result = await Service().CreateAsync(NewBatch(), CancellationToken.None);

        Assert.Contains(field, result.Error.Details!.Keys);
    }

    // ---- Adding students ----

    private void StudentsExist(params string[] emails)
    {
        IReadOnlyList<StudentLookup> found = emails
            .Select(email =>
            {
                EmailNormalizer.TryNormalize(email, out _, out var key);
                return new StudentLookup { Id = Guid.NewGuid(), EmailKey = key, FullName = email };
            })
            .ToList();
        _subscriptions.FindStudentsByEmailAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(found);
    }

    [Fact]
    public async Task Adding_nobody_is_refused()
    {
        var result = await Service().AddStudentsAsync(CrmTestData.BatchId, new AddStudentsToBatchRequest(), CancellationToken.None);

        Assert.Contains("emails", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task Adding_to_a_batch_that_does_not_exist_is_not_found()
    {
        _batches.GetAsync(TestData.TenantId, CrmTestData.BatchId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<BatchRecord?>(null));

        var result = await Service().AddStudentsAsync(
            CrmTestData.BatchId,
            new AddStudentsToBatchRequest { Emails = ["ananya@gmail.com"] },
            CancellationToken.None);

        Assert.Equal("BATCH_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task Addresses_that_are_not_students_are_reported_and_nothing_is_written()
    {
        _batches.GetAsync(TestData.TenantId, CrmTestData.BatchId, Arg.Any<CancellationToken>()).Returns(Batch());
        StudentsExist();

        var result = await Service().AddStudentsAsync(
            CrmTestData.BatchId,
            new AddStudentsToBatchRequest { Emails = ["ghost@gmail.com", "Ghost@Gmail.com"] },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.Added);
        Assert.Equal(new[] { "ghost@gmail.com" }, result.Value.NotFound);
        await _batches.DidNotReceiveWithAnyArgs().AddStudentsAsync(default, default, default, default!, default);
    }

    [Fact]
    public async Task Students_are_added_and_the_rest_are_sorted_into_not_found_and_already_there()
    {
        _batches.GetAsync(TestData.TenantId, CrmTestData.BatchId, Arg.Any<CancellationToken>()).Returns(Batch());
        var added = Guid.NewGuid();
        var already = Guid.NewGuid();
        IReadOnlyList<StudentLookup> found =
        [
            new StudentLookup { Id = added, EmailKey = Key("new@gmail.com"), FullName = "New Student" },
            new StudentLookup { Id = already, EmailKey = Key("old@gmail.com"), FullName = "Old Student" },
        ];
        _subscriptions.FindStudentsByEmailAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(found);
        IReadOnlyList<BatchAddRecord> outcomes =
        [
            new BatchAddRecord { Outcome = "added", StudentId = added },
            new BatchAddRecord { Outcome = "already", StudentId = already },
        ];
        _batches.AddStudentsAsync(TestData.TenantId, TestData.AdminId, CrmTestData.BatchId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(outcomes);

        var result = await Service().AddStudentsAsync(
            CrmTestData.BatchId,
            new AddStudentsToBatchRequest { Emails = ["new@gmail.com", "old@gmail.com", "ghost@gmail.com"] },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.Added);
        Assert.Equal(new[] { "ghost@gmail.com" }, result.Value.NotFound);
        Assert.Equal(new[] { "old@gmail.com" }, result.Value.AlreadyInBatch);
    }

    [Theory]
    [InlineData(60, 59, "has only 1 seat left, and you are adding 2.")]
    [InlineData(60, 58, "has only 2 seats left, and you are adding 2.")]
    [InlineData(60, 60, "is full.")]
    public async Task A_batch_without_room_says_how_many_seats_are_left(int seats, int filled, string ending)
    {
        _batches.GetAsync(TestData.TenantId, CrmTestData.BatchId, Arg.Any<CancellationToken>()).Returns(Batch(seats, filled));
        StudentsExist("one@gmail.com", "two@gmail.com");
        IReadOnlyList<BatchAddRecord> outcomes = [new BatchAddRecord { Outcome = "batch_full" }];
        _batches.AddStudentsAsync(TestData.TenantId, TestData.AdminId, CrmTestData.BatchId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(outcomes);

        var result = await Service().AddStudentsAsync(
            CrmTestData.BatchId,
            new AddStudentsToBatchRequest { Emails = ["one@gmail.com", "two@gmail.com"] },
            CancellationToken.None);

        Assert.Equal("BATCH_FULL", result.Error.Code);
        Assert.EndsWith(ending, result.Error.Message);
    }

    private static string Key(string email)
    {
        EmailNormalizer.TryNormalize(email, out _, out var key);
        return key;
    }
}

public sealed class StudentAdminServiceTests
{
    private readonly IStudentAdminRepository _students = Substitute.For<IStudentAdminRepository>();

    private StudentAdminService Service(bool withTenant = true) => new(
        _students,
        CrmTestData.SignedIn(TestData.AdminId, withTenant ? TestData.TenantId : null, Roles.InstituteAdmin),
        new AddStudentRequestValidator());

    private static StudentRowRecord Row(Guid? id = null, long total = 1) => new()
    {
        Total = total,
        Id = id ?? CrmTestData.StudentId,
        FullName = "Ananya Iyer",
        Email = "ananya.iyer@gmail.com",
        Phone = "9876543210",
        City = "Kota",
        BatchId = CrmTestData.BatchId,
        BatchName = "JEE 2027 · Kota",
        SeriesNames = ["JEE Main 2027", "JEE Advanced 2027"],
        TestsTaken = 14,
        AvgPercentile = 91.4m,
        LastActiveAt = new DateTimeOffset(2026, 12, 3, 20, 0, 0, TimeSpan.Zero),
        Status = "active",
    };

    private void RowsAre(params StudentRowRecord[] rows)
    {
        IReadOnlyList<StudentRowRecord> list = rows;
        _students.ListAsync(TestData.TenantId, Arg.Any<StudentFilter>(), Arg.Any<CancellationToken>()).Returns(list);
    }

    [Fact]
    public async Task Listing_students_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).ListAsync(new StudentQuery(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task The_page_carries_the_rows_the_totals_and_the_cities()
    {
        RowsAre(Row(total: 42));
        _students.GetTotalsAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(new StudentTotalsRecord { Students = 42, ActiveLast7Days = 30 });
        _students.ListCitiesAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<string>>(["Kota", "Pune"]));

        var result = await Service().ListAsync(new StudentQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value.Total);
        Assert.Equal(30, result.Value.Totals.ActiveLast7Days);
        Assert.Equal(new[] { "Kota", "Pune" }, result.Value.Cities);
        Assert.Equal("Ananya Iyer", Assert.Single(result.Value.Items).Name);
    }

    [Fact]
    public async Task The_sort_the_status_and_the_search_are_cleaned_before_they_reach_the_database()
    {
        RowsAre();
        _students.GetTotalsAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(new StudentTotalsRecord());
        _students.ListCitiesAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<string>>([]));

        await Service().ListAsync(
            new StudentQuery { Sort = "password", Status = "banned", Search = "  ananya ", City = " ", Order = "DESC", Page = 2, PageSize = 10 },
            CancellationToken.None);

        await _students.Received(1).ListAsync(
            TestData.TenantId,
            Arg.Is<StudentFilter>(filter =>
                filter.Sort == "name" && filter.Status == null && filter.Search == "ananya" && filter.City == null
                && filter.Descending && filter.Offset == 10 && filter.Limit == 10),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_known_sort_key_is_matched_without_regard_to_case()
    {
        RowsAre();
        _students.GetTotalsAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(new StudentTotalsRecord());
        _students.ListCitiesAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<string>>([]));

        await Service().ListAsync(new StudentQuery { Sort = "AVGPERCENTILE", Status = "invited" }, CancellationToken.None);

        await _students.Received(1).ListAsync(
            TestData.TenantId,
            Arg.Is<StudentFilter>(filter => filter.Sort == "avgPercentile" && filter.Status == "invited" && !filter.Descending),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_export_has_every_student_with_series_joined_and_the_last_active_day_in_india()
    {
        RowsAre(Row());

        var result = await Service().ExportAsync(new StudentQuery { Page = 3, PageSize = 5 }, CancellationToken.None);

        var lines = result.Value.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Name,Email,Phone,City,Batch,Series,Tests taken,Average percentile,Last active,Status", lines[0]);

        // 20:00 UTC on 3 December is 01:30 on 4 December in India.
        Assert.Equal("Ananya Iyer,ananya.iyer@gmail.com,9876543210,Kota,JEE 2027 · Kota,JEE Main 2027; JEE Advanced 2027,14,91.4,2026-12-04,active", lines[1]);
        await _students.Received(1).ListAsync(TestData.TenantId, Arg.Is<StudentFilter>(filter => filter.Offset == 0 && filter.Limit == null), Arg.Any<CancellationToken>());
    }

    // ---- Adding one ----

    private static AddStudentRequest NewStudent() => new()
    {
        Name = "  Ananya Iyer ",
        Email = " Ananya.Iyer@Gmail.com ",
        Phone = "98765 43210",
        City = " Kota ",
    };

    [Fact]
    public async Task A_student_who_fails_the_form_rules_is_not_added()
    {
        var result = await Service().AddAsync(NewStudent() with { Email = "ananya" }, CancellationToken.None);

        Assert.Contains("email", result.Error.Details!.Keys);
        await _students.DidNotReceiveWithAnyArgs().AddAsync(default, default, default!, default);
    }

    [Fact]
    public async Task A_student_is_cleaned_saved_and_read_back_as_stored()
    {
        StudentWrite? written = null;
        _students.AddAsync(TestData.TenantId, TestData.AdminId, Arg.Do<StudentWrite>(write => written = write), Arg.Any<CancellationToken>()).Returns("ok");
        _students.ListAsync(TestData.TenantId, Arg.Any<StudentFilter>(), Arg.Any<CancellationToken>())
            .Returns(call => (IReadOnlyList<StudentRowRecord>)[Row(written!.Id)]);

        var result = await Service().AddAsync(NewStudent() with { BatchId = CrmTestData.BatchId }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Ananya Iyer", written!.FullName);
        Assert.Equal("9876543210", written.Phone);
        Assert.Equal("Kota", written.City);
        Assert.Equal(CrmTestData.BatchId, written.BatchId);
        Assert.Equal(written.Id, result.Value.Id);
    }

    [Theory]
    [InlineData("duplicate_email", "email")]
    [InlineData("series_not_found", "seriesIds")]
    public async Task A_student_the_database_turns_down_is_shown_on_its_field(string code, string field)
    {
        _students.AddAsync(TestData.TenantId, TestData.AdminId, Arg.Any<StudentWrite>(), Arg.Any<CancellationToken>()).Returns(code);

        var result = await Service().AddAsync(NewStudent(), CancellationToken.None);

        Assert.Contains(field, result.Error.Details!.Keys);
    }

    [Theory]
    [InlineData("batch_not_found", "BATCH_NOT_FOUND")]
    [InlineData("batch_full", "BATCH_FULL")]
    public async Task A_missing_or_full_batch_says_so(string code, string error)
    {
        _students.AddAsync(TestData.TenantId, TestData.AdminId, Arg.Any<StudentWrite>(), Arg.Any<CancellationToken>()).Returns(code);

        var result = await Service().AddAsync(NewStudent() with { BatchId = CrmTestData.BatchId }, CancellationToken.None);

        Assert.Equal(error, result.Error.Code);
    }
}

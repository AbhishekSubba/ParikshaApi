using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Catalog;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Catalog;
using Pariksha.Domain.Identity;
using static Pariksha.Application.Tests.AssessmentTestData;

namespace Pariksha.Application.Tests;

public sealed class SeriesServiceTests
{
    private readonly ISeriesRepository _series = Substitute.For<ISeriesRepository>();
    private readonly ISubscriptionRepository _subscriptions = Substitute.For<ISubscriptionRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ITenantContext _tenantContext = Substitute.For<ITenantContext>();
    private readonly FakeClock _clock = new();
    private readonly SeriesService _service;

    private SeriesWrite? _created;
    private CouponWrite? _coupon;

    public SeriesServiceTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.UserId.Returns(TestData.AdminId);
        _currentUser.TenantId.Returns(TestData.TenantId);
        _currentUser.Role.Returns(Roles.InstituteAdmin);
        _tenantContext.TenantId.Returns(TestData.TenantId);
        _tenantContext.Slug.Returns("kota-classes");

        _series.ListAsync(TestData.TenantId, Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<SeriesRecord>>([]));
        _series.GetAsync(TestData.TenantId, SeriesId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<SeriesRecord?>(Series()));
        _series.ListCouponsAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CouponRecord>>([]));
        _series.GetPublishedBySlugAsync(TestData.TenantId, "jee-main-2027-test-series", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<SeriesRecord?>(Series(status: SeriesStatuses.Published)));
        _series.ListTestsAsync(TestData.TenantId, SeriesId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<SeriesTestRecord>>([]));

        _series.CreateAsync(
                TestData.TenantId,
                TestData.AdminId,
                Arg.Any<Guid>(),
                Arg.Do<SeriesWrite>(write => _created = write),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<SeriesCreated>.Success(new SeriesCreated { Id = SeriesId, Slug = "jee-main-2027-test-series" })));
        _series.UpdateAsync(
                TestData.TenantId,
                TestData.AdminId,
                SeriesId,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));
        _series.UpdatePricingAsync(
                TestData.TenantId,
                TestData.AdminId,
                SeriesId,
                Arg.Any<decimal>(),
                Arg.Any<decimal>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));
        _series.CreateCouponAsync(
                TestData.TenantId,
                TestData.AdminId,
                Arg.Do<CouponWrite>(write => _coupon = write),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        _service = new SeriesService(
            _series,
            _subscriptions,
            _currentUser,
            _tenantContext,
            _clock,
            new CreateSeriesRequestValidator(),
            new UpdateSeriesRequestValidator(),
            new UpdatePricingRequestValidator(),
            new CreateCouponRequestValidator(),
            new GrantSeriesRequestValidator());
    }

    private static void AssertInvalid(Result result, string field)
    {
        Assert.True(result.IsFailure);
        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.True(
            result.Error.Details!.ContainsKey(field),
            $"Expected a problem with \"{field}\" but the details were: {string.Join(", ", result.Error.Details.Keys)}");
    }

    private static CreateSeriesRequest NewSeries() => new()
    {
        Name = "JEE Main 2027 Test Series",
        Exam = "jee-main",
        Price = 2999m,
        Mrp = 4999m,
        ValidityMonths = 12,
    };

    private void SeriesIs(SeriesRecord series) =>
        _series.GetAsync(TestData.TenantId, SeriesId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<SeriesRecord?>(series));

    // ---- Admin: reading ----

    [Fact]
    public async Task The_admin_list_has_each_series_with_its_own_coupons_and_the_totals()
    {
        var other = new SeriesRecord { Id = Guid.CreateVersion7(), Name = "NEET 2027", ExamCode = "neet-ug" };
        _series.ListAsync(TestData.TenantId, Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<SeriesRecord>>([Series(), other]));
        _series.ListCouponsAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CouponRecord>>([Coupon("SAVE10", seriesId: SeriesId)]));
        _series.GetSummaryAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new SeriesSummaryRecord { SeriesCount = 2, Enrolments = 40, EarnedThisYear = 119960m }));

        var result = await _service.ListAdminAsync(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.Equal(new[] { "SAVE10" }, result.Value.Items[0].Coupons.Select(coupon => coupon.Code).ToArray());
        Assert.Empty(result.Value.Items[1].Coupons);
        Assert.Equal(2, result.Value.Summary.SeriesCount);
        Assert.Equal(119960m, result.Value.Summary.EarnedThisYear);

        // The admin sees drafts too.
        await _series.Received(1).ListAsync(TestData.TenantId, Arg.Is<bool>(publishedOnly => !publishedOnly), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_options_carry_no_money()
    {
        _series.ListOptionsAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<SeriesOptionRecord>>(
                [new SeriesOptionRecord { Id = SeriesId, Name = "JEE Main 2027 Test Series", ExamCode = "jee-main" }]));

        var result = await _service.ListOptionsAsync(CancellationToken.None);

        Assert.True(result.IsSuccess);
        var option = Assert.Single(result.Value);
        Assert.Equal("jee-main", option.Exam);
        Assert.Equal("JEE Main 2027 Test Series", option.Name);
    }

    [Fact]
    public async Task A_super_admin_without_an_institute_cannot_list_series()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _service.ListAdminAsync(CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(Errors.TenantRequired.Code, result.Error.Code);
    }

    // ---- Admin: creating ----

    [Fact]
    public async Task A_new_series_starts_as_a_draft_with_text_from_its_exam()
    {
        var result = await _service.CreateAsync(NewSeries(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var created = Assert.IsType<SeriesWrite>(_created);
        Assert.Equal("jee-main", created.ExamCode);
        Assert.Equal(SeriesSlug.From("JEE Main 2027 Test Series"), created.SlugBase);
        Assert.Equal(SeriesText.DefaultTagline("JEE Main"), created.Tagline);
        Assert.Equal(SeriesText.DefaultFeatures("JEE Main"), created.Features.ToArray());
        Assert.Equal(2999m, created.Price);
        Assert.Equal(4999m, created.Mrp);
        Assert.Equal(12, created.ValidityMonths);
        Assert.Equal(0, created.FreeTestCount);
    }

    [Fact]
    public async Task The_name_is_trimmed_before_it_is_saved()
    {
        await _service.CreateAsync(NewSeries() with { Name = "   JEE Main 2027 Test Series  " }, CancellationToken.None);

        Assert.Equal("JEE Main 2027 Test Series", Assert.IsType<SeriesWrite>(_created).Name);
    }

    [Fact]
    public async Task A_second_series_with_the_same_name_is_refused_whatever_its_case()
    {
        _series.ListAsync(TestData.TenantId, Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<SeriesRecord>>([Series()]));

        var result = await _service.CreateAsync(NewSeries() with { Name = "jee main 2027 TEST series" }, CancellationToken.None);

        AssertInvalid(result, "name");
        await _series.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default, default!, default);
    }

    [Fact]
    public async Task An_mrp_below_the_price_is_refused()
    {
        var result = await _service.CreateAsync(NewSeries() with { Price = 3000m, Mrp = 2999m }, CancellationToken.None);

        AssertInvalid(result, "mrp");
    }

    [Fact]
    public async Task A_price_with_three_decimals_is_refused()
    {
        var result = await _service.CreateAsync(NewSeries() with { Price = 2999.999m, Mrp = 4999m }, CancellationToken.None);

        AssertInvalid(result, "price");
    }

    [Fact]
    public async Task An_unknown_exam_and_a_short_name_are_both_reported()
    {
        var result = await _service.CreateAsync(NewSeries() with { Name = "JEE", Exam = "cat-mba" }, CancellationToken.None);

        AssertInvalid(result, "name");
        AssertInvalid(result, "exam");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(37)]
    public async Task A_validity_outside_one_to_thirty_six_months_is_refused(int months)
    {
        var result = await _service.CreateAsync(NewSeries() with { ValidityMonths = months }, CancellationToken.None);

        AssertInvalid(result, "validityMonths");
    }

    // ---- Admin: updating ----

    [Fact]
    public async Task A_series_with_a_test_can_be_published()
    {
        SeriesIs(Series(testCount: 3, status: SeriesStatuses.Draft));

        var result = await _service.UpdateAsync(
            SeriesId,
            new UpdateSeriesRequest { Name = "JEE Main 2027 Test Series", Tagline = "Mocks in the real pattern.", Status = SeriesStatuses.Published },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _series.Received(1).UpdateAsync(
            TestData.TenantId,
            TestData.AdminId,
            SeriesId,
            "JEE Main 2027 Test Series",
            "Mocks in the real pattern.",
            SeriesStatuses.Published,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_series_with_no_test_cannot_be_published()
    {
        SeriesIs(Series(testCount: 0, status: SeriesStatuses.Draft));

        var result = await _service.UpdateAsync(
            SeriesId,
            new UpdateSeriesRequest { Name = "JEE Main 2027 Test Series", Tagline = "Mocks.", Status = SeriesStatuses.Published },
            CancellationToken.None);

        AssertInvalid(result, "status");
        await _series.DidNotReceiveWithAnyArgs().UpdateAsync(default, default, default, default!, default!, default!, default);
    }

    [Fact]
    public async Task A_published_series_with_no_upcoming_test_can_still_be_saved_as_published()
    {
        SeriesIs(Series(testCount: 0, status: SeriesStatuses.Published));

        var result = await _service.UpdateAsync(
            SeriesId,
            new UpdateSeriesRequest { Name = "JEE Main 2027 Test Series", Tagline = "Mocks.", Status = SeriesStatuses.Published },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task A_status_other_than_draft_or_published_is_refused()
    {
        var result = await _service.UpdateAsync(
            SeriesId,
            new UpdateSeriesRequest { Name = "JEE Main 2027 Test Series", Tagline = "Mocks.", Status = "archived" },
            CancellationToken.None);

        AssertInvalid(result, "status");
    }

    [Fact]
    public async Task An_unknown_series_cannot_be_updated()
    {
        var result = await _service.UpdateAsync(
            Guid.CreateVersion7(),
            new UpdateSeriesRequest { Name = "JEE Main 2027 Test Series", Tagline = "Mocks.", Status = SeriesStatuses.Draft },
            CancellationToken.None);

        Assert.Equal("SERIES_NOT_FOUND", result.Error.Code);
    }

    // ---- Admin: pricing ----

    [Fact]
    public async Task New_prices_are_saved()
    {
        var result = await _service.UpdatePricingAsync(
            SeriesId,
            new UpdatePricingRequest { Price = 1999m, Mrp = 3999m, ValidityMonths = 6, FreeTestCount = 2 },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _series.Received(1).UpdatePricingAsync(
            TestData.TenantId, TestData.AdminId, SeriesId, 1999m, 3999m, 6, 2, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task More_free_tests_than_the_series_has_are_refused()
    {
        SeriesIs(Series(testCount: 4));

        var result = await _service.UpdatePricingAsync(
            SeriesId,
            new UpdatePricingRequest { Price = 1999m, Mrp = 3999m, ValidityMonths = 6, FreeTestCount = 5 },
            CancellationToken.None);

        AssertInvalid(result, "freeTestCount");
    }

    [Fact]
    public async Task A_series_with_no_tests_yet_may_still_make_one_test_free()
    {
        SeriesIs(Series(testCount: 0));

        var one = await _service.UpdatePricingAsync(
            SeriesId,
            new UpdatePricingRequest { Price = 1999m, Mrp = 3999m, ValidityMonths = 6, FreeTestCount = 1 },
            CancellationToken.None);
        var two = await _service.UpdatePricingAsync(
            SeriesId,
            new UpdatePricingRequest { Price = 1999m, Mrp = 3999m, ValidityMonths = 6, FreeTestCount = 2 },
            CancellationToken.None);

        Assert.True(one.IsSuccess);
        AssertInvalid(two, "freeTestCount");
    }

    [Fact]
    public async Task A_negative_number_of_free_tests_is_refused()
    {
        var result = await _service.UpdatePricingAsync(
            SeriesId,
            new UpdatePricingRequest { Price = 1999m, Mrp = 3999m, ValidityMonths = 6, FreeTestCount = -1 },
            CancellationToken.None);

        AssertInvalid(result, "freeTestCount");
    }

    // ---- Admin: coupons ----

    [Fact]
    public async Task A_coupon_code_is_saved_in_capitals_and_ends_at_midnight_in_india()
    {
        var result = await _service.CreateCouponAsync(
            SeriesId,
            new CreateCouponRequest { Code = " save500 ", Kind = CouponKinds.Amount, Value = 500m, EndsOn = new DateOnly(2026, 12, 31), MaxUses = 100 },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var coupon = Assert.IsType<CouponWrite>(_coupon);
        Assert.Equal("SAVE500", coupon.Code);
        Assert.Equal(CouponKinds.Amount, coupon.Kind);
        Assert.Equal(500m, coupon.Value);
        Assert.Equal(SeriesId, coupon.SeriesId);
        Assert.Equal(100, coupon.MaxUses);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.FromHours(5.5)), coupon.EndsAt);
    }

    [Fact]
    public async Task A_coupon_with_no_end_date_never_ends()
    {
        await _service.CreateCouponAsync(
            SeriesId,
            new CreateCouponRequest { Code = "WELCOME", Kind = CouponKinds.Percent, Value = 15m },
            CancellationToken.None);

        var coupon = Assert.IsType<CouponWrite>(_coupon);
        Assert.Null(coupon.EndsAt);
        Assert.Null(coupon.MaxUses);
    }

    [Fact]
    public async Task A_coupon_can_end_today_in_india()
    {
        // 09:30 UTC on 5 December is 15:00 on 5 December in India.
        var result = await _service.CreateCouponAsync(
            SeriesId,
            new CreateCouponRequest { Code = "TODAY10", Kind = CouponKinds.Percent, Value = 10m, EndsOn = new DateOnly(2026, 12, 5) },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task A_coupon_cannot_end_in_the_past()
    {
        var result = await _service.CreateCouponAsync(
            SeriesId,
            new CreateCouponRequest { Code = "OLD10", Kind = CouponKinds.Percent, Value = 10m, EndsOn = new DateOnly(2026, 12, 4) },
            CancellationToken.None);

        AssertInvalid(result, "endsOn");
        await _series.DidNotReceiveWithAnyArgs().CreateCouponAsync(default, default, default!, default);
    }

    [Fact]
    public async Task An_amount_coupon_must_leave_something_to_pay()
    {
        var result = await _service.CreateCouponAsync(
            SeriesId,
            new CreateCouponRequest { Code = "FREE2999", Kind = CouponKinds.Amount, Value = 2999m },
            CancellationToken.None);

        AssertInvalid(result, "value");
        Assert.Contains("₹2998", result.Error.Details!["value"][0]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(91)]
    public async Task A_percentage_must_be_between_one_and_ninety(int percent)
    {
        var result = await _service.CreateCouponAsync(
            SeriesId,
            new CreateCouponRequest { Code = "PCT", Kind = CouponKinds.Percent, Value = percent },
            CancellationToken.None);

        AssertInvalid(result, "value");
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("HAS SPACE")]
    [InlineData("WAY-TOO-LONG-A-CODE-X")]
    public async Task A_code_must_be_four_to_sixteen_letters_and_numbers(string code)
    {
        var result = await _service.CreateCouponAsync(
            SeriesId,
            new CreateCouponRequest { Code = code, Kind = CouponKinds.Percent, Value = 10m },
            CancellationToken.None);

        AssertInvalid(result, "code");
    }

    [Fact]
    public async Task A_code_that_is_already_used_comes_back_as_the_database_reports_it()
    {
        Result taken = Errors.ValidationField("code", "This coupon code is already used.");
        _series.CreateCouponAsync(TestData.TenantId, TestData.AdminId, Arg.Any<CouponWrite>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(taken));

        var result = await _service.CreateCouponAsync(
            SeriesId,
            new CreateCouponRequest { Code = "SAVE10", Kind = CouponKinds.Percent, Value = 10m },
            CancellationToken.None);

        AssertInvalid(result, "code");
    }

    [Fact]
    public async Task A_coupon_for_an_unknown_series_is_not_found()
    {
        var result = await _service.CreateCouponAsync(
            Guid.CreateVersion7(),
            new CreateCouponRequest { Code = "SAVE10", Kind = CouponKinds.Percent, Value = 10m },
            CancellationToken.None);

        Assert.Equal("SERIES_NOT_FOUND", result.Error.Code);
    }

    // ---- Admin: manual access ----

    private static readonly Guid Rahul = Guid.Parse("00000000-0000-7000-8000-000000000e11");
    private static readonly Guid Amit = Guid.Parse("00000000-0000-7000-8000-000000000e12");

    private List<(Guid Student, string Source, DateTimeOffset From, DateTimeOffset Until)> GrantsAreRecorded()
    {
        var grants = new List<(Guid Student, string Source, DateTimeOffset From, DateTimeOffset Until)>();
        _subscriptions.GrantAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<decimal>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var student = call.ArgAt<Guid>(2);
                grants.Add((student, call.ArgAt<string>(4), call.ArgAt<DateTimeOffset>(8), call.ArgAt<DateTimeOffset>(9)));
                return Task.FromResult<SubscriptionGrant?>(new SubscriptionGrant { Id = Guid.CreateVersion7(), Extended = student == Amit });
            });
        return grants;
    }

    [Fact]
    public async Task Students_are_found_by_their_gmail_key_and_the_result_counts_new_and_longer_access()
    {
        var grants = GrantsAreRecorded();
        _subscriptions.FindStudentsByEmailAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<StudentLookup>>(
            [
                new StudentLookup { Id = Rahul, EmailKey = "rahulsharma@gmail.com", FullName = "Rahul Sharma" },
                new StudentLookup { Id = Amit, EmailKey = "amit@example.com", FullName = "Amit Verma" },
            ]));

        var result = await _service.GrantAsync(
            SeriesId,
            new GrantSeriesRequest { Emails = ["Rahul.Sharma+jee@Gmail.com", "amit@example.com", "ghost@example.com", "AMIT@example.com"] },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.Granted);
        Assert.Equal(1, result.Value.Extended);
        Assert.Equal(new[] { "ghost@example.com" }, result.Value.NotFound.ToArray());

        // Each address was looked up once, by its key.
        await _subscriptions.Received(1).FindStudentsByEmailAsync(
            TestData.TenantId,
            Arg.Is<IReadOnlyCollection<string>>(keys =>
                keys.Count == 3 && keys.Contains("rahulsharma@gmail.com") && keys.Contains("amit@example.com") && keys.Contains("ghost@example.com")),
            Arg.Any<CancellationToken>());

        Assert.Equal(2, grants.Count);
        Assert.All(grants, grant => Assert.Equal(SubscriptionSources.Manual, grant.Source));
    }

    [Fact]
    public async Task Without_a_date_access_lasts_as_long_as_the_series_from_now()
    {
        var grants = GrantsAreRecorded();
        SeriesIs(Series(validityMonths: 6));
        _subscriptions.FindStudentsByEmailAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<StudentLookup>>(
                [new StudentLookup { Id = Rahul, EmailKey = "rahul@example.com" }]));

        await _service.GrantAsync(SeriesId, new GrantSeriesRequest { Emails = ["rahul@example.com"] }, CancellationToken.None);

        var grant = Assert.Single(grants);
        Assert.Equal(_clock.UtcNow, grant.From);
        Assert.Equal(_clock.UtcNow.AddMonths(6), grant.Until);
    }

    [Fact]
    public async Task A_date_ends_access_at_midnight_in_india_after_that_day()
    {
        var grants = GrantsAreRecorded();
        _subscriptions.FindStudentsByEmailAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<StudentLookup>>(
                [new StudentLookup { Id = Rahul, EmailKey = "rahul@example.com" }]));

        await _service.GrantAsync(
            SeriesId,
            new GrantSeriesRequest { Emails = ["rahul@example.com"], ValidUntil = new DateOnly(2027, 3, 31) },
            CancellationToken.None);

        Assert.Equal(CouponDates.EndsAtFor(new DateOnly(2027, 3, 31)), Assert.Single(grants).Until);
    }

    [Fact]
    public async Task A_last_day_in_the_past_is_refused()
    {
        var result = await _service.GrantAsync(
            SeriesId,
            new GrantSeriesRequest { Emails = ["rahul@example.com"], ValidUntil = new DateOnly(2026, 12, 4) },
            CancellationToken.None);

        AssertInvalid(result, "validUntil");
    }

    [Fact]
    public async Task At_least_one_valid_email_is_needed()
    {
        var none = await _service.GrantAsync(SeriesId, new GrantSeriesRequest(), CancellationToken.None);
        var bad = await _service.GrantAsync(SeriesId, new GrantSeriesRequest { Emails = ["not an email"] }, CancellationToken.None);

        AssertInvalid(none, "emails");
        AssertInvalid(bad, "emails");
    }

    [Fact]
    public async Task Access_cannot_be_given_for_an_unknown_series()
    {
        var result = await _service.GrantAsync(
            Guid.CreateVersion7(),
            new GrantSeriesRequest { Emails = ["rahul@example.com"] },
            CancellationToken.None);

        Assert.Equal("SERIES_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task Taking_access_away_works_once()
    {
        _subscriptions.RevokeAsync(TestData.TenantId, Rahul, SeriesId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));
        _subscriptions.RevokeAsync(TestData.TenantId, Amit, SeriesId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(false));

        var revoked = await _service.RevokeAsync(SeriesId, Rahul, CancellationToken.None);
        var missing = await _service.RevokeAsync(SeriesId, Amit, CancellationToken.None);

        Assert.True(revoked.IsSuccess);
        Assert.True(missing.IsFailure);
        Assert.Equal("SUBSCRIPTION_NOT_FOUND", missing.Error.Code);
    }

    // ---- Public pages ----

    [Fact]
    public async Task The_public_list_has_only_published_series()
    {
        _series.ListAsync(TestData.TenantId, Arg.Is<bool>(publishedOnly => publishedOnly), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<SeriesRecord>>([Series(status: SeriesStatuses.Published)]));

        var result = await _service.ListPublishedAsync(CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value);
        Assert.Equal("jee-main-2027-test-series", item.Slug);
        Assert.Equal("3 full tests and 2 chapter tests", item.TestSummary);
    }

    [Fact]
    public async Task The_public_pages_need_an_institute_in_the_header()
    {
        _tenantContext.TenantId.Returns((Guid?)null);

        var list = await _service.ListPublishedAsync(CancellationToken.None);
        var page = await _service.GetBySlugAsync("jee-main-2027-test-series", CancellationToken.None);
        var quote = await _service.QuoteAsync("jee-main-2027-test-series", null, CancellationToken.None);

        Assert.Equal(Errors.TenantRequired.Code, list.Error.Code);
        Assert.Equal(Errors.TenantRequired.Code, page.Error.Code);
        Assert.Equal(Errors.TenantRequired.Code, quote.Error.Code);
    }

    [Fact]
    public async Task A_series_page_is_found_by_slug_whatever_the_case_or_spaces()
    {
        _series.ListTestsAsync(TestData.TenantId, SeriesId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<SeriesTestRecord>>(
            [
                new SeriesTestRecord { Id = Guid.CreateVersion7(), Name = "Test 1", Kind = "full", OpensAt = Now.AddDays(1), QuestionCount = 75, DurationMinutes = 180 },
                new SeriesTestRecord { Id = Guid.CreateVersion7(), Name = "Test 2", Kind = "full", OpensAt = Now.AddDays(8), QuestionCount = 75, DurationMinutes = 180 },
            ]));

        var result = await _service.GetBySlugAsync("  JEE-Main-2027-Test-Series ", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(SeriesId, result.Value.Id);

        // One test is free, and it is the earliest.
        Assert.Equal(new[] { true, false }, result.Value.Tests.Select(test => test.IsFree).ToArray());
    }

    [Fact]
    public async Task A_series_that_is_not_published_has_no_public_page()
    {
        var result = await _service.GetBySlugAsync("a-draft-series", CancellationToken.None);

        Assert.Equal("SERIES_NOT_FOUND", result.Error.Code);
    }

    // ---- Quotes ----

    private void CouponIs(CouponRecord? coupon, string code = "SAVE10") =>
        _series.FindCouponAsync(TestData.TenantId, code, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CouponRecord?>(coupon));

    [Fact]
    public async Task Without_a_coupon_the_student_pays_the_price()
    {
        var result = await _service.QuoteAsync("jee-main-2027-test-series", null, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2999m, result.Value.Price);
        Assert.Equal(0m, result.Value.Discount);
        Assert.Equal(2999m, result.Value.Payable);
        Assert.Null(result.Value.CouponCode);
        await _series.DidNotReceiveWithAnyArgs().FindCouponAsync(default, default!, default);
    }

    [Fact]
    public async Task A_blank_coupon_is_the_same_as_none()
    {
        var result = await _service.QuoteAsync("jee-main-2027-test-series", "   ", CancellationToken.None);

        Assert.Equal(2999m, result.Value.Payable);
    }

    [Fact]
    public async Task A_percentage_coupon_takes_off_that_share_in_rupees_and_paise()
    {
        CouponIs(Coupon());

        var result = await _service.QuoteAsync("jee-main-2027-test-series", " save10 ", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(299.90m, result.Value.Discount);
        Assert.Equal(2699.10m, result.Value.Payable);
        Assert.Equal("SAVE10", result.Value.CouponCode);
    }

    [Fact]
    public async Task A_coupon_never_makes_a_series_free()
    {
        CouponIs(Coupon("BIG500", CouponKinds.Amount, 5000m), "BIG500");

        var result = await _service.QuoteAsync("jee-main-2027-test-series", "BIG500", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1m, result.Value.Payable);
        Assert.Equal(2998m, result.Value.Discount);
    }

    [Fact]
    public async Task A_coupon_for_all_series_works_on_any_series()
    {
        CouponIs(Coupon(seriesId: null));

        var result = await _service.QuoteAsync("jee-main-2027-test-series", "SAVE10", CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task An_unknown_code_is_a_coupon_error_with_the_message_in_the_details()
    {
        CouponIs(null);

        var result = await _service.QuoteAsync("jee-main-2027-test-series", "NOPE", CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("COUPON_INVALID", result.Error.Code);
        Assert.Equal("This coupon code is not valid.", result.Error.Details!["coupon"][0]);
    }

    [Fact]
    public async Task A_coupon_has_a_message_for_every_reason_it_cannot_be_used()
    {
        var cases = new (CouponRecord Coupon, string Message)[]
        {
            (Coupon(seriesId: Guid.CreateVersion7()), "This coupon is not valid for this series."),
            (Coupon(active: false), "This coupon is no longer active."),
            (Coupon(startsAt: Now.AddDays(2)), "This coupon is not active yet."),
            (Coupon(endsAt: Now.AddMinutes(-1)), "This coupon has expired."),
            (Coupon(used: 5, maxUses: 5), "This coupon has been used the maximum number of times."),
        };

        foreach (var (coupon, message) in cases)
        {
            CouponIs(coupon);

            var result = await _service.QuoteAsync("jee-main-2027-test-series", "SAVE10", CancellationToken.None);

            Assert.Equal("COUPON_INVALID", result.Error.Code);
            Assert.Equal(message, result.Error.Details!["coupon"][0]);
        }
    }

    [Fact]
    public async Task A_quote_for_an_unknown_series_is_not_found()
    {
        var result = await _service.QuoteAsync("nothing-here", "SAVE10", CancellationToken.None);

        Assert.Equal("SERIES_NOT_FOUND", result.Error.Code);
    }
}

public sealed class PricingPlansTests
{
    [Fact]
    public void There_are_three_plans_and_one_is_highlighted()
    {
        Assert.Equal(new[] { "plan-single", "plan-all-access", "plan-crash" }, PricingPlans.All.Select(plan => plan.Id).ToArray());
        Assert.Equal(new[] { "plan-all-access" }, PricingPlans.All.Where(plan => plan.Highlighted).Select(plan => plan.Id).ToArray());
    }

    [Fact]
    public void Every_plan_has_a_price_features_and_a_known_action()
    {
        foreach (var plan in PricingPlans.All)
        {
            Assert.True(plan.Price > 0, plan.Id);
            Assert.NotEmpty(plan.Features);
            Assert.Contains(plan.Action, new[] { "browse", "buy" });
            Assert.False(string.IsNullOrWhiteSpace(plan.Cta), plan.Id);
        }
    }
}

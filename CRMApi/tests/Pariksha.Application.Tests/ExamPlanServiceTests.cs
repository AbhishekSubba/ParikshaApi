using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Catalog;

namespace Pariksha.Application.Tests;

public sealed class ExamPlanServiceTests
{
    private static readonly Guid PlanId = Guid.CreateVersion7();
    private static readonly DateTimeOffset Now = new(2027, 1, 2, 10, 0, 0, TimeSpan.Zero);

    private readonly IExamPlanRepository _plans = Substitute.For<IExamPlanRepository>();
    private readonly ISubscriptionRepository _students = Substitute.For<ISubscriptionRepository>();
    private readonly ISeriesRepository _coupons = Substitute.For<ISeriesRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ITenantContext _tenantContext = Substitute.For<ITenantContext>();
    private readonly IClock _clock = Substitute.For<IClock>();
    private readonly ExamPlanService _service;
    private ExamPlanWrite? _saved;
    private string _answer = PlanSaveCodes.Ok;

    public ExamPlanServiceTests()
    {
        _currentUser.UserId.Returns(TestData.AdminId);
        _currentUser.TenantId.Returns(TestData.TenantId);
        _tenantContext.TenantId.Returns(TestData.TenantId);
        _clock.UtcNow.Returns(Now);
        _plans.SaveAsync(TestData.TenantId, TestData.AdminId, Arg.Do<ExamPlanWrite>(plan => _saved = plan), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(_answer));
        _plans.ListExamsAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<ExamFreeTests>>(
        [
            new ExamFreeTests { Code = "ssc-cgl", Name = "SSC CGL", FreeTestCount = 5 },
            new ExamFreeTests { Code = "ssc-chsl", Name = "SSC CHSL", FreeTestCount = 1 },
        ]));
        _service = new ExamPlanService(_plans, _students, _coupons, _currentUser, _tenantContext, _clock,
            new SaveExamPlanRequestValidator(), new SetFreeTestsRequestValidator(), new GivePlanRequestValidator(), new CreateCouponRequestValidator());
        _coupons.ListPlanCouponsAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CouponRecord>>([]));
    }

    private void Stored(params ExamPlanRecord[] plans) =>
        _plans.ListAsync(TestData.TenantId, Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ExamPlanRecord>>(plans));

    private static SaveExamPlanRequest Request(params ExamPlanItem[] items) => new() { Name = " Combo ", Price = 80, Items = items };

    [Fact]
    public async Task A_new_combo_without_numbers_shares_the_free_tests()
    {
        _plans.ListAsync(TestData.TenantId, false, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<IReadOnlyList<ExamPlanRecord>>([new ExamPlanRecord { Id = _saved!.Id, Name = _saved.Name }]));

        var result = await _service.SaveAsync(
            null, Request(new ExamPlanItem { ExamCode = "ssc-cgl" }, new ExamPlanItem { ExamCode = "ssc-chsl" }), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Combo", _saved!.Name);
        Assert.Equal(new int?[] { 2, 3 }, _saved.Items.Select(item => item.FreeTests).ToArray());
    }

    [Theory]
    [InlineData(PlanSaveCodes.Locked, "EXAM_PLAN_LOCKED")]
    [InlineData(PlanSaveCodes.NotFound, "EXAM_PLAN_NOT_FOUND")]
    [InlineData(PlanSaveCodes.DuplicateName, "VALIDATION_FAILED")]
    public async Task What_the_database_refuses_is_passed_on(string answer, string code)
    {
        _answer = answer;

        var result = await _service.SaveAsync(PlanId, Request(new ExamPlanItem { ExamCode = "ssc-cgl" }), CancellationToken.None);

        Assert.Equal(code, result.Error.Code);
    }

    [Fact]
    public async Task A_plan_with_an_unknown_exam_or_the_same_one_twice_is_not_saved()
    {
        var unknown = await _service.SaveAsync(null, Request(new ExamPlanItem { ExamCode = "gate" }), CancellationToken.None);
        var twice = await _service.SaveAsync(
            null, Request(new ExamPlanItem { ExamCode = "ssc-cgl" }, new ExamPlanItem { ExamCode = "ssc-cgl" }), CancellationToken.None);
        var empty = await _service.SaveAsync(null, Request(), CancellationToken.None);

        Assert.All(new[] { unknown, twice, empty }, result => Assert.Equal("VALIDATION_FAILED", result.Error.Code));
        Assert.Null(_saved);
    }

    [Fact]
    public async Task Visitors_get_the_plans_on_sale_with_free_tests_no_higher_than_the_exam_has()
    {
        Stored(new ExamPlanRecord
        {
            Id = PlanId, Name = "Combo", Price = 80, ValidityMonths = 12, IsOnSale = true,
            Items = """[{"examCode":"ssc-cgl","seriesId":null,"seriesName":null,"freeTests":2},{"examCode":"ssc-chsl","seriesId":null,"seriesName":null,"freeTests":3}]""",
        });

        var result = await _service.ListPublicAsync(CancellationToken.None);

        var plan = Assert.Single(result.Value.Plans);
        Assert.Equal(new int?[] { 2, 1 }, plan.Items.Select(item => item.FreeTests).ToArray());
        await _plans.Received(1).ListAsync(TestData.TenantId, true, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "COUPON_INVALID")]
    public async Task A_plan_takes_only_its_own_coupon(bool own, string? error)
    {
        Stored(new ExamPlanRecord { Id = PlanId, Name = "SSC year", Price = 500, IsOnSale = true });
        _coupons.FindCouponAsync(TestData.TenantId, "YEAR20", Arg.Any<CancellationToken>()).Returns(Task.FromResult<CouponRecord?>(
            new CouponRecord { Code = "YEAR20", Kind = CouponKinds.Percent, Value = 20, Active = true, ExamPlanId = own ? PlanId : null }));

        var result = await _service.QuoteAsync(PlanId, "year20", CancellationToken.None);

        if (error is null)
        {
            Assert.Equal((500m, 100m, 400m, "YEAR20"), (result.Value.Price, result.Value.Discount, result.Value.Payable, result.Value.CouponCode));
        }
        else
        {
            Assert.Equal(error, result.Error.Code);
        }
    }

    [Theory]
    [InlineData("amount", 500, null, "value")]
    [InlineData("percent", 95, null, "value")]
    [InlineData("percent", 10, "2026-12-31", "endsOn")]
    public async Task A_plan_coupon_that_breaks_a_rule_is_not_saved(string kind, int value, string? endsOn, string field)
    {
        Stored(new ExamPlanRecord { Id = PlanId, Name = "SSC year", Price = 500 });

        var result = await _service.CreateCouponAsync(
            PlanId,
            new CreateCouponRequest { Code = "YEAR20", Kind = kind, Value = value, EndsOn = endsOn is null ? null : DateOnly.Parse(endsOn, System.Globalization.CultureInfo.InvariantCulture) },
            CancellationToken.None);

        Assert.Contains(field, result.Error.Details!.Keys);
        await _coupons.DidNotReceiveWithAnyArgs().CreateCouponAsync(default, default, default!, default);
    }

    [Fact]
    public async Task A_plan_coupon_is_saved_for_that_plan_only()
    {
        Stored(new ExamPlanRecord { Id = PlanId, Name = "SSC year", Price = 500 });
        CouponWrite? saved = null;
        _coupons.CreateCouponAsync(TestData.TenantId, TestData.AdminId, Arg.Do<CouponWrite>(coupon => saved = coupon), Arg.Any<CancellationToken>()).Returns(Result.Success());

        var result = await _service.CreateCouponAsync(PlanId, new CreateCouponRequest { Code = "year20", Kind = "percent", Value = 20 }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(("YEAR20", (Guid?)PlanId, (Guid?)null), (saved!.Code, saved.ExamPlanId, saved.SeriesId));
    }

    [Fact]
    public async Task Giving_a_plan_keeps_the_price_paid_and_names_the_emails_that_are_not_students()
    {
        Stored(new ExamPlanRecord { Id = PlanId, Name = "SSC CGL" });
        var student = Guid.CreateVersion7();
        _students.FindStudentsByEmailAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<StudentLookup>>([new StudentLookup { Id = student, EmailKey = "asha@example.com" }]));
        _plans.GiveAsync(TestData.TenantId, TestData.AdminId, student, PlanId, 50m, Now, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<StudentPlanGrant?>(new StudentPlanGrant { Extended = true }));

        var result = await _service.GiveAsync(
            PlanId, new GivePlanRequest { Emails = ["asha@example.com", "nobody@example.com"], PricePaid = 50 }, CancellationToken.None);

        Assert.Equal(1, result.Value.Extended);
        Assert.Equal(new[] { "nobody@example.com" }, result.Value.NotFound);
    }

    [Fact]
    public async Task An_unknown_plan_cannot_be_given_and_a_missing_record_cannot_be_taken_back()
    {
        Stored();

        var given = await _service.GiveAsync(PlanId, new GivePlanRequest { Emails = ["asha@example.com"] }, CancellationToken.None);
        var taken = await _service.RevokeAsync(Guid.CreateVersion7(), CancellationToken.None);

        Assert.Equal("EXAM_PLAN_NOT_FOUND", given.Error.Code);
        Assert.Equal("STUDENT_PLAN_NOT_FOUND", taken.Error.Code);
    }
}

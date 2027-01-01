using System.Text.Json;
using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Catalog;

namespace Pariksha.Application.Tests;

public sealed class PricingPlanServiceTests
{
    private readonly IPricingPlanRepository _plans = Substitute.For<IPricingPlanRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ITenantContext _tenantContext = Substitute.For<ITenantContext>();
    private readonly PricingPlanService _service;
    private PricingPlanRecord? _saved;

    public PricingPlanServiceTests()
    {
        _currentUser.UserId.Returns(TestData.AdminId);
        _currentUser.TenantId.Returns(TestData.TenantId);
        _tenantContext.TenantId.Returns(TestData.TenantId);
        _plans.UpdateAsync(TestData.TenantId, TestData.AdminId, Arg.Do<PricingPlanRecord>(plan => _saved = plan), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<PricingPlanRecord>().Id == "plan-single"));
        _service = new PricingPlanService(_plans, _currentUser, _tenantContext, new CreatePricingPlanRequestValidator(), new UpdatePricingPlanRequestValidator());
    }

    private static UpdatePricingPlanRequest Request() => new()
    {
        Name = " Single series ",
        Tag = "One exam",
        Summary = "For one year.",
        Price = 2999,
        PriceNote = "per series",
        Cta = "Choose",
        Visible = true,
        Features = [new PlanFeatureDto { Text = " All tests ", Shown = true }, new PlanFeatureDto { Text = "Solutions", Shown = false }],
        HiddenParts = ["price"],
    };

    private void Stored(params string[] hiddenParts) =>
        _plans.ListAsync(TestData.TenantId, Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<PricingPlanRecord>>(
        [
            new PricingPlanRecord
            {
                Id = "plan-single", Name = "Single series", Tag = "One exam", Summary = "Secret summary", Price = 2999, PriceNote = "per series",
                Features = ["All tests", "Solutions"], HiddenFeatures = ["Solutions"], Cta = "Choose", Action = "browse", IsVisible = true, HiddenParts = hiddenParts,
            },
        ]));

    [Fact]
    public async Task A_visitor_never_receives_what_is_hidden()
    {
        Stored("tag", "summary", "price", "button");

        var result = await _service.ListPublicAsync(CancellationToken.None);

        var json = JsonSerializer.Serialize(result.Value, JsonSerializerOptions.Web);
        Assert.Equal("""[{"id":"plan-single","name":"Single series","features":["All tests"],"highlighted":false,"action":"browse"}]""", json);
        await _plans.Received(1).ListAsync(TestData.TenantId, true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_visitor_sees_every_part_that_is_not_hidden()
    {
        Stored();

        var plan = Assert.Single((await _service.ListPublicAsync(CancellationToken.None)).Value);

        Assert.Equal(("One exam", "Secret summary", 2999m, "per series", "Choose"), (plan.Tag, plan.Summary, plan.Price, plan.PriceNote, plan.Cta));
    }

    [Fact]
    public async Task The_admin_sees_hidden_parts_and_lines_too()
    {
        Stored("price");

        var plan = Assert.Single((await _service.ListAdminAsync(CancellationToken.None)).Value);

        Assert.Equal(2999m, plan.Price);
        Assert.Equal(new[] { "price" }, plan.HiddenParts);
        Assert.Equal(new[] { true, false }, plan.Features.Select(feature => feature.Shown).ToArray());
        await _plans.Received(1).ListAsync(TestData.TenantId, false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_update_is_trimmed_and_saved()
    {
        Stored("price");
        var result = await _service.UpdateAsync("plan-single", Request(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Single series", _saved!.Name);
        Assert.Equal(new[] { "All tests", "Solutions" }, _saved.Features);
        Assert.Equal(new[] { "Solutions" }, _saved.HiddenFeatures);
        Assert.Equal(new[] { "price" }, _saved.HiddenParts);
        Assert.True(_saved.IsVisible);
        Assert.Equal("browse", result.Value.Action);
    }

    [Fact]
    public async Task An_unknown_card_is_not_found()
    {
        var result = await _service.UpdateAsync("plan-none", Request(), CancellationToken.None);

        Assert.Equal("PRICING_PLAN_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task Nobody_signed_in_cannot_save()
    {
        _currentUser.UserId.Returns((Guid?)null);

        Assert.True((await _service.UpdateAsync("plan-single", Request(), CancellationToken.None)).IsFailure);
        Assert.Null(_saved);
    }

    public static TheoryData<string, UpdatePricingPlanRequest> Bad => new()
    {
        { "name", Request() with { Name = " " } },
        { "tag", Request() with { Tag = "" } },
        { "tag", Request() with { Tag = new string('x', 31) } },
        { "summary", Request() with { Summary = "" } },
        { "summary", Request() with { Summary = new string('x', 201) } },
        { "price", Request() with { Price = 0 } },
        { "price", Request() with { Price = 1.234m } },
        { "priceNote", Request() with { PriceNote = new string('x', 41) } },
        { "cta", Request() with { Cta = "" } },
        { "features", Request() with { Features = [new PlanFeatureDto { Text = " " }] } },
        { "features", Request() with { Features = [new PlanFeatureDto { Text = "A" }, new PlanFeatureDto { Text = "A " }] } },
        { "features", Request() with { Features = Enumerable.Range(0, 13).Select(i => new PlanFeatureDto { Text = $"Line {i}" }).ToList() } },
        { "hiddenParts", Request() with { HiddenParts = ["name"] } },
    };

    [Theory]
    [MemberData(nameof(Bad))]
    public async Task A_bad_card_is_refused_with_the_field_named(string field, UpdatePricingPlanRequest request)
    {
        var result = await _service.UpdateAsync("plan-single", request, CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Equal(field, Assert.Single(result.Error.Details!).Key);
        Assert.Null(_saved);
    }

    [Fact]
    public async Task A_new_card_is_saved_with_its_own_id_and_action()
    {
        PricingPlanRecord? created = null;
        _plans.CreateAsync(TestData.TenantId, TestData.AdminId, Arg.Do<PricingPlanRecord>(plan => created = plan), Arg.Any<CancellationToken>()).Returns(true);

        var result = await _service.CreateAsync(NewCard("buy"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.StartsWith("plan-", created!.Id);
        Assert.Equal(created.Id, result.Value.Id);
        Assert.Equal(("Single series", "buy"), (created.Name, created.Action));
        Assert.Equal("buy", result.Value.Action);
    }

    [Fact]
    public async Task A_new_card_is_refused_when_the_page_is_full()
    {
        var result = await _service.CreateAsync(NewCard("browse"), CancellationToken.None);

        Assert.Equal("PRICING_PLANS_FULL", result.Error.Code);
    }

    [Theory]
    [InlineData("", "action")]
    [InlineData("other", "action")]
    public async Task A_new_card_needs_a_known_action(string action, string field)
    {
        var result = await _service.CreateAsync(NewCard(action), CancellationToken.None);

        Assert.Equal(field, Assert.Single(result.Error.Details!).Key);
        await _plans.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default);
    }

    [Fact]
    public async Task A_new_card_follows_the_rules_of_an_update()
    {
        var result = await _service.CreateAsync(NewCard("buy") with { Name = " ", Price = 0 }, CancellationToken.None);

        Assert.Equal(new[] { "name", "price" }, result.Error.Details!.Keys.Order().ToArray());
    }

    private static CreatePricingPlanRequest NewCard(string action) => new()
    {
        Name = " Single series ", Tag = "One exam", Summary = "For one year.", Price = 2999, Cta = "Choose", Visible = true, Action = action,
    };

    [Fact]
    public async Task A_hidden_part_may_be_empty()
    {
        Stored();
        var result = await _service.UpdateAsync(
            "plan-single", Request() with { Tag = "", Summary = "", Cta = "", HiddenParts = ["tag", "summary", "button"] }, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }
}

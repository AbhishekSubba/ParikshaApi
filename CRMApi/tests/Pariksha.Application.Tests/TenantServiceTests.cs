using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Tests;

public sealed class TenantServiceTests
{
    private readonly ITenantRepository _tenants = Substitute.For<ITenantRepository>();
    private readonly FakeClock _clock = new();
    private readonly TenantService _service;

    public TenantServiceTests()
    {
        _service = new TenantService(
            _tenants,
            _clock,
            new CreateTenantRequestValidator(),
            new UpdateTenantRequestValidator());
    }

    private static CreateTenantRequest ValidRequest(Func<CreateTenantRequest, CreateTenantRequest>? change = null)
    {
        var request = new CreateTenantRequest(
            Slug: "kota-classes",
            Name: " Kota Classes ",
            LegalName: "Kota Classes Pvt Ltd",
            Plan: "starter",
            ContactEmail: "info@kota.in",
            ContactPhone: "  ",
            AddressLine1: "1 Main Rd",
            AddressLine2: null,
            City: "Kota",
            StateCode: "08",
            Pincode: "324005",
            GstRegistered: true,
            Gstin: "08ABCDE1234F1Z5",
            TrialDays: 14,
            AdminName: "Meera Joshi",
            AdminEmail: "Meera.Joshi@Gmail.com");

        return change is null ? request : change(request);
    }

    private void CreateWillSucceed() =>
        _tenants.CreateAsync(Arg.Any<NewTenant>(), Arg.Any<CancellationToken>())
            .Returns(Result<Tenant>.Success(TestData.ExistingTenant()));

    // ---- List ----

    [Fact]
    public async Task A_status_filter_that_is_not_known_is_a_validation_error()
    {
        var result = await _service.ListAsync(null, "paused", 1, 20, CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("status", result.Error.Details!.Keys);
        await _tenants.DidNotReceiveWithAnyArgs().ListAsync(default!, default);
    }

    [Fact]
    public async Task Paging_is_clamped_and_the_search_is_trimmed()
    {
        _tenants.ListAsync(Arg.Any<TenantListQuery>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<Tenant>([], 0, 1, 100));

        await _service.ListAsync("  kota ", "active", -3, 100_000, CancellationToken.None);

        await _tenants.Received(1).ListAsync(new TenantListQuery("kota", "active", 1, 100), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_blank_search_means_no_search()
    {
        _tenants.ListAsync(Arg.Any<TenantListQuery>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<Tenant>([], 0, 1, 20));

        await _service.ListAsync("   ", null, 1, 20, CancellationToken.None);

        await _tenants.Received(1).ListAsync(new TenantListQuery(null, null, 1, 20), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_list_keeps_the_totals_and_maps_each_institute()
    {
        _tenants.ListAsync(Arg.Any<TenantListQuery>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<Tenant>([TestData.ExistingTenant()], 41, 3, 20));

        var result = await _service.ListAsync(null, null, 3, 20, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(41, result.Value.Total);
        Assert.Equal(3, result.Value.Page);
        var item = Assert.Single(result.Value.Items);
        Assert.Equal("kota-classes", item.Slug);
        Assert.Equal("trial", item.Status);
    }

    // ---- Get ----

    [Fact]
    public async Task An_unknown_institute_is_not_found()
    {
        _tenants.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Tenant?)null);

        var result = await _service.GetAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal("INSTITUTE_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task A_known_institute_is_returned_with_its_gst_fields()
    {
        _tenants.GetAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(TestData.ExistingTenant());

        var result = await _service.GetAsync(TestData.TenantId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(TestData.TenantId, result.Value.Id);
        Assert.Equal("999293", result.Value.SacCode);
        Assert.Equal(18m, result.Value.GstRate);
    }

    // ---- Create ----

    [Fact]
    public async Task A_trial_institute_gets_an_end_date_and_a_clean_first_admin()
    {
        CreateWillSucceed();

        var result = await _service.CreateAsync(ValidRequest(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _tenants.Received(1).CreateAsync(
            Arg.Is<NewTenant>(tenant =>
                tenant.Id != Guid.Empty
                && tenant.AdminUserId != Guid.Empty
                && tenant.AdminUserId != tenant.Id
                && tenant.Slug == "kota-classes"
                && tenant.Name == "Kota Classes"
                && tenant.Status == TenantStatuses.Trial
                && tenant.TrialEndsAt == _clock.UtcNow.AddDays(14)
                && tenant.ContactPhone == null
                && tenant.AdminEmail == "meera.joshi@gmail.com"
                && tenant.AdminEmailKey == "meerajoshi@gmail.com"
                && tenant.AdminName == "Meera Joshi"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Zero_trial_days_means_active_with_no_end_date()
    {
        CreateWillSucceed();

        await _service.CreateAsync(ValidRequest(request => request with { TrialDays = 0 }), CancellationToken.None);

        await _tenants.Received(1).CreateAsync(
            Arg.Is<NewTenant>(tenant => tenant.Status == TenantStatuses.Active && tenant.TrialEndsAt == null),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("Kota Classes")]
    [InlineData("kota--classes")]
    [InlineData("-kota")]
    [InlineData("ab")]
    [InlineData("KOTA")]
    public async Task A_slug_with_the_wrong_shape_is_a_validation_error(string slug)
    {
        var result = await _service.CreateAsync(ValidRequest(request => request with { Slug = slug }), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("slug", result.Error.Details!.Keys);
        await _tenants.DidNotReceiveWithAnyArgs().CreateAsync(default!, default);
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("api")]
    [InlineData("swagger")]
    public async Task A_reserved_slug_is_refused(string slug)
    {
        var result = await _service.CreateAsync(ValidRequest(request => request with { Slug = slug }), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("slug", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task Gst_registered_without_a_gstin_is_a_validation_error()
    {
        var result = await _service.CreateAsync(ValidRequest(request => request with { Gstin = null }), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("gstin", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task A_gstin_with_the_wrong_shape_is_refused()
    {
        var result = await _service.CreateAsync(ValidRequest(request => request with { Gstin = "NOT-A-GSTIN" }), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("gstin", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task A_gstin_from_another_state_is_refused()
    {
        // 27 is Maharashtra, the institute says 08 (Rajasthan).
        var result = await _service.CreateAsync(ValidRequest(request => request with { Gstin = "27ABCDE1234F1Z5" }), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("gstin", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task An_institute_that_is_not_gst_registered_needs_no_gstin()
    {
        CreateWillSucceed();

        var result = await _service.CreateAsync(
            ValidRequest(request => request with { GstRegistered = false, Gstin = null }),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData("8")]
    [InlineData("0A")]
    [InlineData("008")]
    public async Task A_state_code_must_be_two_digits(string stateCode)
    {
        var result = await _service.CreateAsync(
            ValidRequest(request => request with { StateCode = stateCode, GstRegistered = false, Gstin = null }),
            CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("stateCode", result.Error.Details!.Keys);
    }

    [Theory]
    [InlineData("32400")]
    [InlineData("3240055")]
    [InlineData("32400A")]
    public async Task A_pincode_must_be_six_digits(string pincode)
    {
        var result = await _service.CreateAsync(ValidRequest(request => request with { Pincode = pincode }), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("pincode", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task Every_problem_is_reported_together()
    {
        var result = await _service.CreateAsync(
            ValidRequest(request => request with { Slug = "A", Pincode = "1", AdminEmail = "nope", TrialDays = 400 }),
            CancellationToken.None);

        var fields = result.Error.Details!.Keys;
        Assert.Contains("slug", fields);
        Assert.Contains("pincode", fields);
        Assert.Contains("adminEmail", fields);
        Assert.Contains("trialDays", fields);
    }

    [Fact]
    public async Task A_slug_that_is_taken_comes_back_as_a_slug_error()
    {
        _tenants.CreateAsync(Arg.Any<NewTenant>(), Arg.Any<CancellationToken>())
            .Returns(Result<Tenant>.Failure(Errors.SlugTaken));

        var result = await _service.CreateAsync(ValidRequest(), CancellationToken.None);

        Assert.Contains("slug", result.Error.Details!.Keys);
    }

    // ---- Update (platform) ----

    [Fact]
    public async Task A_platform_update_with_an_unknown_status_is_refused()
    {
        var result = await _service.UpdateAsync(TestData.TenantId, new UpdateTenantRequest("pro", "paused", null), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("status", result.Error.Details!.Keys);
        await _tenants.DidNotReceiveWithAnyArgs().UpdatePlatformAsync(default, default!, default!, default, default);
    }

    [Fact]
    public async Task A_platform_update_of_an_unknown_institute_is_not_found()
    {
        _tenants.UpdatePlatformAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns((Tenant?)null);

        var result = await _service.UpdateAsync(Guid.NewGuid(), new UpdateTenantRequest("pro", "active", null), CancellationToken.None);

        Assert.Equal("INSTITUTE_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task A_platform_update_trims_the_plan_and_returns_the_new_state()
    {
        _tenants.UpdatePlatformAsync(TestData.TenantId, "pro", "suspended", null, Arg.Any<CancellationToken>())
            .Returns(TestData.ExistingTenant(TenantStatuses.Suspended));

        var result = await _service.UpdateAsync(TestData.TenantId, new UpdateTenantRequest(" pro ", "suspended", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("suspended", result.Value.Status);
    }
}

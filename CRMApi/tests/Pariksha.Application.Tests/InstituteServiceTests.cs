using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Tests;

public sealed class InstituteServiceTests
{
    private readonly ITenantRepository _tenants = Substitute.For<ITenantRepository>();
    private readonly ITenantContext _tenantContext = Substitute.For<ITenantContext>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly InstituteService _service;

    public InstituteServiceTests()
    {
        _currentUser.TenantId.Returns(TestData.TenantId);
        _tenantContext.TenantId.Returns(TestData.TenantId);
        _service = new InstituteService(_tenants, _tenantContext, _currentUser, new UpdateInstituteRequestValidator());
    }

    private static UpdateInstituteRequest ValidUpdate(Func<UpdateInstituteRequest, UpdateInstituteRequest>? change = null)
    {
        var request = new UpdateInstituteRequest(
            Name: "Kota Classes",
            LegalName: "Kota Classes Pvt Ltd",
            LogoUrl: "https://cdn.example/logo.png",
            PrimaryColor: "#1F4E79",
            ContactEmail: "info@kota.in",
            ContactPhone: null,
            AddressLine1: "1 Main Rd",
            AddressLine2: null,
            City: "Kota",
            StateCode: "08",
            Pincode: "324005",
            GstRegistered: true,
            Gstin: "08ABCDE1234F1Z5",
            Timezone: "Asia/Kolkata",
            DefaultLanguage: "en");

        return change is null ? request : change(request);
    }

    [Fact]
    public async Task The_public_view_needs_an_institute_from_the_header()
    {
        _tenantContext.TenantId.Returns((Guid?)null);

        var result = await _service.GetPublicAsync(CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task The_public_view_shows_only_what_the_login_page_needs()
    {
        _tenants.GetAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(TestData.ExistingTenant());

        var result = await _service.GetPublicAsync(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("kota-classes", result.Value.Slug);
        Assert.Equal("Kota Classes", result.Value.Name);
        Assert.Equal("en", result.Value.DefaultLanguage);
    }

    [Fact]
    public async Task The_signed_in_institute_must_exist()
    {
        _tenants.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Tenant?)null);

        var result = await _service.GetCurrentAsync(CancellationToken.None);

        Assert.Equal("INSTITUTE_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task A_super_admin_has_no_institute_of_their_own()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _service.GetCurrentAsync(CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task An_update_is_saved_for_the_signed_in_institute_with_clean_values()
    {
        _tenants.UpdateProfileAsync(Arg.Any<Guid>(), Arg.Any<TenantProfile>(), Arg.Any<CancellationToken>())
            .Returns(TestData.ExistingTenant());

        var result = await _service.UpdateCurrentAsync(
            ValidUpdate(request => request with { Name = "  Kota Classes ", ContactPhone = "   ", LogoUrl = "" }),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _tenants.Received(1).UpdateProfileAsync(
            TestData.TenantId,
            Arg.Is<TenantProfile>(profile =>
                profile.Name == "Kota Classes"
                && profile.ContactPhone == null
                && profile.LogoUrl == null
                && profile.Gstin == "08ABCDE1234F1Z5"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Switching_gst_off_clears_the_stored_gstin()
    {
        _tenants.UpdateProfileAsync(Arg.Any<Guid>(), Arg.Any<TenantProfile>(), Arg.Any<CancellationToken>())
            .Returns(TestData.ExistingTenant());

        await _service.UpdateCurrentAsync(ValidUpdate(request => request with { GstRegistered = false }), CancellationToken.None);

        await _tenants.Received(1).UpdateProfileAsync(
            TestData.TenantId,
            Arg.Is<TenantProfile>(profile => !profile.GstRegistered && profile.Gstin == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_logo_must_be_an_https_link()
    {
        var result = await _service.UpdateCurrentAsync(
            ValidUpdate(request => request with { LogoUrl = "http://cdn.example/logo.png" }),
            CancellationToken.None);

        Assert.Contains("logoUrl", result.Error.Details!.Keys);
    }

    [Theory]
    [InlineData("blue")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    public async Task A_colour_must_look_like_a_hex_code(string colour)
    {
        var result = await _service.UpdateCurrentAsync(ValidUpdate(request => request with { PrimaryColor = colour }), CancellationToken.None);

        Assert.Contains("primaryColor", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task The_language_must_be_english_or_hindi()
    {
        var result = await _service.UpdateCurrentAsync(ValidUpdate(request => request with { DefaultLanguage = "fr" }), CancellationToken.None);

        Assert.Contains("defaultLanguage", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task A_timezone_nobody_knows_is_refused()
    {
        var result = await _service.UpdateCurrentAsync(ValidUpdate(request => request with { Timezone = "Mars/Olympus" }), CancellationToken.None);

        Assert.Contains("timezone", result.Error.Details!.Keys);
        await _tenants.DidNotReceiveWithAnyArgs().UpdateProfileAsync(default, default!, default);
    }

    [Fact]
    public async Task Updating_an_institute_that_vanished_is_not_found()
    {
        _tenants.UpdateProfileAsync(Arg.Any<Guid>(), Arg.Any<TenantProfile>(), Arg.Any<CancellationToken>()).Returns((Tenant?)null);

        var result = await _service.UpdateCurrentAsync(ValidUpdate(), CancellationToken.None);

        Assert.Equal("INSTITUTE_NOT_FOUND", result.Error.Code);
    }
}

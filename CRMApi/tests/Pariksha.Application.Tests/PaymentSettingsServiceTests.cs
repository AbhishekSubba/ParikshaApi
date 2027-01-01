using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Tests;

public sealed class PaymentSettingsServiceTests
{
    private const string WebhookUrl = "https://api.pariksha.example/api/v1/webhooks/razorpay/kota-classes";

    private readonly ITenantRepository _tenants = Substitute.For<ITenantRepository>();
    private readonly IWebhookUrls _urls = Substitute.For<IWebhookUrls>();

    public PaymentSettingsServiceTests()
    {
        _tenants.GetAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(TestData.ExistingTenant());
        _urls.RazorpayWebhook("kota-classes").Returns(WebhookUrl);
    }

    private PaymentSettingsService Service(FakeRazorpaySettings settings, bool withTenant = true) => new(
        settings,
        _tenants,
        _urls,
        CrmTestData.SignedIn(TestData.AdminId, withTenant ? TestData.TenantId : null, Roles.Admin));

    [Fact]
    public async Task Reading_the_settings_without_an_institute_is_refused()
    {
        var result = await Service(CrmTestData.PaymentSettings(), withTenant: false).GetAsync(CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task Without_keys_the_admin_still_sees_the_webhook_address()
    {
        var result = await Service(new FakeRazorpaySettings()).GetAsync(CancellationToken.None);

        Assert.Equal(WebhookUrl, result.Value.WebhookUrl);
        Assert.False(result.Value.Configured);
        Assert.False(result.Value.Enabled);
        Assert.False(result.Value.KeysSet);
    }

    [Fact]
    public async Task The_settings_show_the_key_id_and_that_the_secrets_exist_but_never_the_secrets()
    {
        var result = await Service(CrmTestData.PaymentSettings()).GetAsync(CancellationToken.None);

        Assert.Equal(CrmTestData.KeyId, result.Value.KeyId);
        Assert.True(result.Value.KeysSet);
        Assert.True(result.Value.WebhookSecretSet);
        Assert.True(result.Value.Configured);
        Assert.True(result.Value.Enabled);
        Assert.False(result.Value.IsLive);
        Assert.DoesNotContain(CrmTestData.KeySecret, result.Value.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(CrmTestData.WebhookSecret, result.Value.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Settings_without_a_webhook_secret_are_not_yet_configured()
    {
        var result = await Service(CrmTestData.PaymentSettings(withWebhookSecret: false)).GetAsync(CancellationToken.None);

        Assert.False(result.Value.WebhookSecretSet);
        Assert.False(result.Value.Configured);
        Assert.True(result.Value.Enabled);
    }

    [Fact]
    public async Task An_institute_that_has_been_removed_is_not_found()
    {
        _tenants.GetAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Tenant?>(null));

        var result = await Service(CrmTestData.PaymentSettings()).GetAsync(CancellationToken.None);

        Assert.Equal("PLATFORM_NOT_FOUND", result.Error.Code);
    }
}

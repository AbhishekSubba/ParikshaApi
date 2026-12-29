using System.Text;
using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Tests;

public sealed class PaymentSettingsServiceTests
{
    private const string WebhookUrl = "https://api.pariksha.example/api/v1/webhooks/razorpay/kota-classes";
    private const string NewKeySecret = "new-key-secret-1234";
    private const string NewWebhookSecret = "new-webhook-secret-1234";

    private readonly IPaymentRepository _payments = Substitute.For<IPaymentRepository>();
    private readonly ITenantRepository _tenants = Substitute.For<ITenantRepository>();
    private readonly IRazorpayGateway _gateway = Substitute.For<IRazorpayGateway>();
    private readonly IWebhookUrls _urls = Substitute.For<IWebhookUrls>();
    private readonly FakeSecretProtector _secrets = new();

    public PaymentSettingsServiceTests()
    {
        _tenants.GetAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(TestData.ExistingTenant());
        _urls.RazorpayWebhook("kota-classes").Returns(WebhookUrl);
        _gateway.CheckCredentialsAsync(Arg.Any<RazorpayCredentials>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        _payments.SaveSettingsAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<byte[]?>(),
                Arg.Any<byte[]?>(),
                Arg.Any<int>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(true);
    }

    private PaymentSettingsService Service(bool withTenant = true) => new(
        _payments,
        _tenants,
        _gateway,
        _secrets,
        _urls,
        CrmTestData.SignedIn(TestData.AdminId, withTenant ? TestData.TenantId : null, Roles.InstituteAdmin),
        new UpdatePaymentSettingsRequestValidator());

    private void SettingsAre(PaymentSettingsRecord? settings) =>
        _payments.GetSettingsAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(Task.FromResult(settings));

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    public static bool Matches(byte[]? actual, string? expected) =>
        expected is null ? actual is null : actual is not null && actual.SequenceEqual(Bytes(expected));

    private static UpdatePaymentSettingsRequest Update(
        string keyId = CrmTestData.KeyId,
        string? keySecret = null,
        string? webhookSecret = null,
        bool enabled = true) =>
        new() { KeyId = keyId, KeySecret = keySecret, WebhookSecret = webhookSecret, Enabled = enabled };

    // ---- Reading ----

    [Fact]
    public async Task Reading_the_settings_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).GetAsync(CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task An_institute_that_never_set_up_razorpay_sees_the_address_to_paste_into_razorpay()
    {
        SettingsAre(null);

        var result = await Service().GetAsync(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(WebhookUrl, result.Value.WebhookUrl);
        Assert.False(result.Value.Configured);
        Assert.False(result.Value.Enabled);
        Assert.Equal(string.Empty, result.Value.KeyId);
    }

    [Fact]
    public async Task Saved_settings_show_the_key_id_and_that_the_secrets_exist_but_never_the_secrets()
    {
        SettingsAre(CrmTestData.PaymentSettings());

        var result = await Service().GetAsync(CancellationToken.None);

        var settings = result.Value;
        Assert.Equal(CrmTestData.KeyId, settings.KeyId);
        Assert.True(settings.KeySecretSet);
        Assert.True(settings.WebhookSecretSet);
        Assert.True(settings.Configured);
        Assert.True(settings.Enabled);
        Assert.False(settings.IsLive);
        Assert.Equal(WebhookUrl, settings.WebhookUrl);
        Assert.NotNull(settings.UpdatedAt);
    }

    [Fact]
    public async Task Settings_without_a_webhook_secret_are_not_yet_configured()
    {
        SettingsAre(CrmTestData.PaymentSettings(withWebhookSecret: false));

        var result = await Service().GetAsync(CancellationToken.None);

        Assert.False(result.Value.WebhookSecretSet);
        Assert.False(result.Value.Configured);
    }

    [Fact]
    public async Task An_institute_that_has_been_removed_is_not_found()
    {
        _tenants.GetAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Tenant?>(null));

        var result = await Service().GetAsync(CancellationToken.None);

        Assert.Equal("INSTITUTE_NOT_FOUND", result.Error.Code);
    }

    // ---- The first save ----

    [Fact]
    public async Task A_key_id_that_is_not_razorpays_shape_is_refused_before_razorpay_is_asked()
    {
        SettingsAre(null);

        var result = await Service().UpdateAsync(Update("not-a-key", NewKeySecret, NewWebhookSecret), CancellationToken.None);

        Assert.Contains("keyId", result.Error.Details!.Keys);
        await _gateway.DidNotReceiveWithAnyArgs().CheckCredentialsAsync(default!, default);
    }

    [Fact]
    public async Task The_first_save_needs_the_key_secret()
    {
        SettingsAre(null);

        var result = await Service().UpdateAsync(Update(webhookSecret: NewWebhookSecret), CancellationToken.None);

        Assert.Contains("keySecret", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task The_first_save_needs_the_webhook_secret()
    {
        SettingsAre(null);

        var result = await Service().UpdateAsync(Update(keySecret: NewKeySecret), CancellationToken.None);

        Assert.Contains("webhookSecret", result.Error.Details!.Keys);
        await _gateway.DidNotReceiveWithAnyArgs().CheckCredentialsAsync(default!, default);
    }

    [Fact]
    public async Task A_secret_of_only_spaces_counts_as_not_given()
    {
        SettingsAre(null);

        var result = await Service().UpdateAsync(Update(keySecret: "      ", webhookSecret: NewWebhookSecret), CancellationToken.None);

        Assert.Contains("keySecret", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task The_first_save_checks_the_keys_with_razorpay_then_stores_both_secrets_locked()
    {
        _payments.GetSettingsAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns((PaymentSettingsRecord?)null, CrmTestData.PaymentSettings());

        var result = await Service().UpdateAsync(Update(keySecret: NewKeySecret, webhookSecret: NewWebhookSecret), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.Configured);
        await _gateway.Received(1).CheckCredentialsAsync(
            Arg.Is<RazorpayCredentials>(keys => keys.KeyId == CrmTestData.KeyId && keys.KeySecret == NewKeySecret),
            Arg.Any<CancellationToken>());
        await _payments.Received(1).SaveSettingsAsync(
            TestData.TenantId,
            TestData.AdminId,
            CrmTestData.KeyId,
            Arg.Is<byte[]?>(bytes => Matches(bytes, NewKeySecret)),
            Arg.Is<byte[]?>(bytes => Matches(bytes, NewWebhookSecret)),
            1,
            Arg.Is<bool>(live => live == false),
            Arg.Is<bool>(enabled => enabled),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_live_key_marks_the_account_as_live()
    {
        SettingsAre(null);

        await Service().UpdateAsync(
            Update("rzp_live_AbCdEfGh123456", NewKeySecret, NewWebhookSecret, enabled: false),
            CancellationToken.None);

        await _payments.Received(1).SaveSettingsAsync(
            TestData.TenantId,
            TestData.AdminId,
            "rzp_live_AbCdEfGh123456",
            Arg.Any<byte[]?>(),
            Arg.Any<byte[]?>(),
            1,
            Arg.Is<bool>(live => live),
            Arg.Is<bool>(enabled => enabled == false),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Keys_that_razorpay_does_not_accept_are_not_saved()
    {
        SettingsAre(null);
        _gateway.CheckCredentialsAsync(Arg.Any<RazorpayCredentials>(), Arg.Any<CancellationToken>()).Returns(Result.Failure(Errors.RazorpayKeysInvalid));

        var result = await Service().UpdateAsync(Update(keySecret: NewKeySecret, webhookSecret: NewWebhookSecret), CancellationToken.None);

        Assert.Equal("RAZORPAY_KEYS_INVALID", result.Error.Code);
        await _payments.DidNotReceiveWithAnyArgs().SaveSettingsAsync(default, default, default!, default, default, default, default, default, default);
    }

    [Fact]
    public async Task A_save_the_database_refuses_asks_for_both_secrets()
    {
        SettingsAre(null);
        _payments.SaveSettingsAsync(
                Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<byte[]?>(), Arg.Any<byte[]?>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await Service().UpdateAsync(Update(keySecret: NewKeySecret, webhookSecret: NewWebhookSecret), CancellationToken.None);

        Assert.Contains("keySecret", result.Error.Details!.Keys);
    }

    // ---- Changing what is already saved ----

    [Fact]
    public async Task Switching_online_payments_off_does_not_touch_the_secrets_or_ask_razorpay()
    {
        SettingsAre(CrmTestData.PaymentSettings());

        var result = await Service().UpdateAsync(Update(enabled: false), CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _gateway.DidNotReceiveWithAnyArgs().CheckCredentialsAsync(default!, default);
        await _payments.Received(1).SaveSettingsAsync(
            TestData.TenantId,
            TestData.AdminId,
            CrmTestData.KeyId,
            Arg.Is<byte[]?>(bytes => bytes == null),
            Arg.Is<byte[]?>(bytes => bytes == null),
            1,
            Arg.Is<bool>(live => live == false),
            Arg.Is<bool>(enabled => enabled == false),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_different_key_id_needs_its_own_secret()
    {
        SettingsAre(CrmTestData.PaymentSettings());

        var result = await Service().UpdateAsync(Update("rzp_test_ZzYyXxWw987654"), CancellationToken.None);

        Assert.Contains("keySecret", result.Error.Details!.Keys);
        await _payments.DidNotReceiveWithAnyArgs().SaveSettingsAsync(default, default, default!, default, default, default, default, default, default);
    }

    [Fact]
    public async Task A_new_key_secret_for_the_same_key_id_is_checked_and_replaces_only_that_secret()
    {
        SettingsAre(CrmTestData.PaymentSettings());

        var result = await Service().UpdateAsync(Update(keySecret: NewKeySecret), CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _gateway.Received(1).CheckCredentialsAsync(Arg.Is<RazorpayCredentials>(keys => keys.KeySecret == NewKeySecret), Arg.Any<CancellationToken>());
        await _payments.Received(1).SaveSettingsAsync(
            TestData.TenantId,
            TestData.AdminId,
            CrmTestData.KeyId,
            Arg.Is<byte[]?>(bytes => Matches(bytes, NewKeySecret)),
            Arg.Is<byte[]?>(bytes => bytes == null),
            1,
            Arg.Any<bool>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_new_webhook_secret_alone_replaces_only_the_webhook_secret_and_needs_no_razorpay_check()
    {
        SettingsAre(CrmTestData.PaymentSettings());

        var result = await Service().UpdateAsync(Update(webhookSecret: NewWebhookSecret), CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _gateway.DidNotReceiveWithAnyArgs().CheckCredentialsAsync(default!, default);
        await _payments.Received(1).SaveSettingsAsync(
            TestData.TenantId,
            TestData.AdminId,
            CrmTestData.KeyId,
            Arg.Is<byte[]?>(bytes => bytes == null),
            Arg.Is<byte[]?>(bytes => Matches(bytes, NewWebhookSecret)),
            1,
            Arg.Any<bool>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task When_the_encryption_key_has_moved_on_the_secret_that_stays_is_locked_again_with_the_new_key()
    {
        // The table keeps one key version for both secrets, so replacing one means the other is re-locked with the current key.
        _secrets.CurrentVersion = 2;
        SettingsAre(CrmTestData.PaymentSettings(keyVersion: 1));

        var result = await Service().UpdateAsync(Update(webhookSecret: NewWebhookSecret), CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _payments.Received(1).SaveSettingsAsync(
            TestData.TenantId,
            TestData.AdminId,
            CrmTestData.KeyId,
            Arg.Is<byte[]?>(bytes => Matches(bytes, CrmTestData.KeySecret)),
            Arg.Is<byte[]?>(bytes => Matches(bytes, NewWebhookSecret)),
            2,
            Arg.Any<bool>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Settings_saved_with_an_older_key_are_all_locked_again_even_when_only_the_switch_changes()
    {
        _secrets.CurrentVersion = 2;
        SettingsAre(CrmTestData.PaymentSettings(keyVersion: 1));

        await Service().UpdateAsync(Update(enabled: false), CancellationToken.None);

        await _payments.Received(1).SaveSettingsAsync(
            TestData.TenantId,
            TestData.AdminId,
            CrmTestData.KeyId,
            Arg.Is<byte[]?>(bytes => Matches(bytes, CrmTestData.KeySecret)),
            Arg.Is<byte[]?>(bytes => Matches(bytes, CrmTestData.WebhookSecret)),
            2,
            Arg.Any<bool>(),
            Arg.Is<bool>(enabled => enabled == false),
            Arg.Any<CancellationToken>());
    }
}

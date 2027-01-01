using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Pariksha.Infrastructure.Payments;

namespace Pariksha.Infrastructure.Tests;

public sealed class RazorpaySettingsTests
{
    /// <summary>Binds the documented setting names, as the API does.</summary>
    private static RazorpaySettings From(params (string Name, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(item => item.Name, item => (string?)item.Value))
            .Build();
        var options = new PaymentsOptions();
        configuration.GetSection(PaymentsOptions.SectionName).Bind(options);
        return new RazorpaySettings(Options.Create(options));
    }

    [Fact]
    public void The_documented_names_turn_payments_on()
    {
        var settings = From(
            ("Payments:Razorpay:KeyId", " rzp_test_AbCdEfGh123456 "),
            ("Payments:Razorpay:KeySecret", "key-secret"),
            ("Payments:Razorpay:WebhookSecret", "webhook-secret"));

        Assert.True(settings.Enabled);
        Assert.Equal("rzp_test_AbCdEfGh123456", settings.Credentials!.KeyId);
        Assert.Equal("key-secret", settings.Credentials.KeySecret);
        Assert.Equal("webhook-secret", settings.WebhookSecret);
    }

    [Theory]
    [InlineData("rzp_test_AbCdEfGh123456", "")]
    [InlineData("", "key-secret")]
    [InlineData("", "")]
    public void A_missing_key_keeps_payments_off(string keyId, string keySecret)
    {
        var settings = From(("Payments:Razorpay:KeyId", keyId), ("Payments:Razorpay:KeySecret", keySecret));

        Assert.False(settings.Enabled);
        Assert.Null(settings.Credentials);
    }

    [Fact]
    public void Switching_payments_off_keeps_the_keys_for_refunds()
    {
        var settings = From(
            ("Payments:Razorpay:KeyId", "rzp_test_AbCdEfGh123456"),
            ("Payments:Razorpay:KeySecret", "key-secret"),
            ("Payments:Razorpay:Enabled", "false"));

        Assert.False(settings.Enabled);
        Assert.NotNull(settings.Credentials);
    }
}

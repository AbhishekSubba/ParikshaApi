using Pariksha.Domain.Messaging;

namespace Pariksha.Domain.Tests;

public sealed class TemplateRulesTests
{
    [Fact]
    public void Variables_are_found_once_in_the_order_they_appear()
    {
        var variables = TemplateRules.ExtractVariables("Hi [Student name], pay [Amount] by [Due date]. Thank you, [Student name]. [Amount] only.");

        Assert.Equal(new[] { "Student name", "Amount", "Due date" }, variables);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("A message without any variable in it.")]
    public void A_text_without_variables_has_none(string? body)
    {
        Assert.Empty(TemplateRules.ExtractVariables(body));
    }

    [Fact]
    public void Only_the_six_known_variables_can_be_filled()
    {
        var unknown = TemplateRules.FindUnknownVariables("Hi [Student name], your [Colour] test [Test name] is at [Test time] in [Room].");

        Assert.Equal(new[] { "Colour", "Room" }, unknown);
    }

    [Fact]
    public void Every_known_variable_is_known()
    {
        foreach (var name in TemplateVariables.All)
        {
            Assert.True(TemplateVariables.IsKnown(name));
        }

        Assert.Equal(6, TemplateVariables.All.Count);
        Assert.False(TemplateVariables.IsKnown("student name"));
        Assert.False(TemplateVariables.IsKnown(null));
    }

    [Theory]
    [InlineData("Hello [Student name], your fee is due.", true)]
    [InlineData("No brackets at all in this one", true)]
    [InlineData("Hello [Student name", false)]
    [InlineData("Pay ]now[ please", false)]
    [InlineData("Nested [Student [name]] brackets", false)]
    [InlineData("Left over ] bracket", false)]
    [InlineData("Two [Amount][Due date] in a row", true)]
    public void Brackets_must_open_and_close_in_pairs(string body, bool balanced)
    {
        Assert.Equal(balanced, TemplateRules.HasBalancedBrackets(body));
    }
}

public sealed class StopWordsTests
{
    [Theory]
    [InlineData("STOP")]
    [InlineData("Stop.")]
    [InlineData("  stop  ")]
    [InlineData("stop!")]
    [InlineData("Stop all")]
    [InlineData("UNSUBSCRIBE")]
    [InlineData("cancel")]
    [InlineData("End")]
    [InlineData("quit")]
    [InlineData("opt out")]
    [InlineData("opt-out")]
    [InlineData("Stop 🙏")]
    public void A_message_that_is_only_a_stop_word_is_a_stop(string message)
    {
        Assert.True(StopWords.IsStop(message));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("please do not stop the classes")]
    [InlineData("Yes, I will pay tomorrow")]
    [InlineData("stop sending fees reminders")]
    [InlineData("S T O P")]
    [InlineData("12345")]
    public void Any_other_message_is_not_a_stop(string? message)
    {
        Assert.False(StopWords.IsStop(message));
    }
}

public sealed class RetryPolicyTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 5)]
    [InlineData(3, 15)]
    [InlineData(4, 60)]
    [InlineData(9, 60)]
    public void The_wait_grows_with_each_failed_try(int attempts, int minutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(minutes), RetryPolicy.Delay(attempts));
    }

    [Fact]
    public void The_next_try_is_the_wait_after_now()
    {
        var now = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

        Assert.Equal(now.AddMinutes(15), RetryPolicy.NextAttemptAt(3, now));
    }

    [Fact]
    public void A_message_is_tried_five_times_by_default_and_then_given_up()
    {
        Assert.Equal(5, RetryPolicy.DefaultMaxAttempts);
        Assert.True(RetryPolicy.ShouldRetry(4, RetryPolicy.DefaultMaxAttempts));
        Assert.False(RetryPolicy.ShouldRetry(5, RetryPolicy.DefaultMaxAttempts));
        Assert.False(RetryPolicy.ShouldRetry(6, RetryPolicy.DefaultMaxAttempts));
        Assert.False(RetryPolicy.ShouldRetry(1, 1));
    }
}

public sealed class WhatsAppSignaturesTests
{
    private const string Secret = "platform-secret-for-tests";
    private const string Body = """{"events":[{"type":"status","providerMessageId":"wamid.1","status":"delivered"}]}""";

    [Fact]
    public void A_signature_made_with_the_secret_is_accepted()
    {
        var signature = WhatsAppSignatures.Sign(Body, Secret);

        Assert.True(WhatsAppSignatures.Verify(Body, signature, Secret));
    }

    [Fact]
    public void The_signature_is_lower_case_hex_and_is_accepted_in_capitals_too()
    {
        var signature = WhatsAppSignatures.Sign(Body, Secret);

        Assert.Equal(64, signature.Length);
        Assert.Equal(signature.ToLowerInvariant(), signature);
        Assert.True(WhatsAppSignatures.Verify(Body, signature.ToUpperInvariant(), Secret));
    }

    [Fact]
    public void A_changed_body_is_refused()
    {
        var signature = WhatsAppSignatures.Sign(Body, Secret);

        Assert.False(WhatsAppSignatures.Verify(Body.Replace("delivered", "read"), signature, Secret));
    }

    [Fact]
    public void Another_secret_is_refused()
    {
        var signature = WhatsAppSignatures.Sign(Body, "some-other-secret");

        Assert.False(WhatsAppSignatures.Verify(Body, signature, Secret));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-signature")]
    public void A_missing_or_wrong_signature_is_refused(string? signature)
    {
        Assert.False(WhatsAppSignatures.Verify(Body, signature, Secret));
    }

    [Fact]
    public void Without_a_secret_nothing_is_accepted_not_even_a_signature_made_with_nothing()
    {
        var signature = WhatsAppSignatures.Sign(Body, string.Empty);

        Assert.False(WhatsAppSignatures.Verify(Body, signature, string.Empty));
    }

    [Fact]
    public void The_header_has_the_documented_name()
    {
        Assert.Equal("X-Pariksha-Signature", WhatsAppSignatures.HeaderName);
    }
}

public sealed class MessagingConstantsTests
{
    private static readonly Guid BatchId = Guid.Parse("3f2c1d0e-8a4b-4c6d-9e7f-0a1b2c3d4e5f");

    [Fact]
    public void The_fixed_groups_and_a_batch_key_are_audiences()
    {
        Assert.True(AudienceKeys.IsValid(AudienceKeys.OverdueFees));
        Assert.True(AudienceKeys.IsValid(AudienceKeys.AllStudents));
        Assert.True(AudienceKeys.IsValid(AudienceKeys.ForBatch(BatchId)));
    }

    [Fact]
    public void A_batch_key_gives_back_its_batch()
    {
        var key = AudienceKeys.ForBatch(BatchId);

        Assert.Equal("batch:3f2c1d0e-8a4b-4c6d-9e7f-0a1b2c3d4e5f", key);
        Assert.True(AudienceKeys.TryGetBatchId(key, out var batchId));
        Assert.Equal(BatchId, batchId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("everyone")]
    [InlineData("group:overdue")]
    [InlineData("batch:")]
    [InlineData("batch:not-a-guid")]
    [InlineData("batch:3f2c1d0e8a4b4c6d9e7f0a1b2c3d4e5f")]
    [InlineData("batch:3F2C1D0E-8A4B-4C6D-9E7F-0A1B2C3D4E5F")]
    [InlineData("Overdue-Fees")]
    public void Anything_else_is_not_an_audience(string? key)
    {
        Assert.False(AudienceKeys.IsValid(key));
    }

    [Theory]
    [InlineData("draft", "draft")]
    [InlineData("scheduled", "scheduled")]
    [InlineData("sending", "sent")]
    [InlineData("sent", "sent")]
    [InlineData(null, "sent")]
    public void A_campaign_that_is_going_out_shows_as_sent(string? status, string shown)
    {
        Assert.Equal(shown, CampaignStatuses.ToApi(status));
    }

    [Theory]
    [InlineData("now", true)]
    [InlineData("later", true)]
    [InlineData("draft", true)]
    [InlineData("Now", false)]
    [InlineData("tomorrow", false)]
    [InlineData(null, false)]
    public void A_campaign_goes_out_now_later_or_not_yet(string? value, bool valid)
    {
        Assert.Equal(valid, CampaignTimings.IsValid(value));
    }
}

using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Application.Validators;
using Pariksha.Domain.Messaging;

namespace Pariksha.Application.Tests;

/// <summary>The rules the WhatsApp forms are held to. The property names are the field names the React forms show errors on.</summary>
public sealed class MessagingValidatorTests
{
    private static bool Fails<T>(IValidator<T> validator, T request, string property) =>
        validator.Validate(request).Errors.Any(failure => failure.PropertyName == property);

    private static bool Passes<T>(IValidator<T> validator, T request) => validator.Validate(request).IsValid;

    // ---- Templates ----

    private static SaveTemplateRequest Template() => new() { Name = "Fee reminder", Body = MessagingTestData.TemplateBody };

    [Fact]
    public void A_complete_template_passes()
    {
        Assert.True(Passes(new SaveTemplateRequestValidator(), Template()));
    }

    [Fact]
    public void A_template_may_use_all_six_variables()
    {
        var body = "Hi [Student name] of [Batch name]: [Amount] due on [Due date]. Next test [Test name] at [Test time].";

        Assert.True(Passes(new SaveTemplateRequestValidator(), Template() with { Body = body }));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ab ")]
    public void A_template_name_needs_three_letters(string name)
    {
        Assert.True(Fails(new SaveTemplateRequestValidator(), Template() with { Name = name }, "Name"));
    }

    [Fact]
    public void A_template_name_has_a_limit()
    {
        Assert.True(Fails(new SaveTemplateRequestValidator(), Template() with { Name = new string('a', TemplateRules.NameMaxLength + 1) }, "Name"));
        Assert.True(Passes(new SaveTemplateRequestValidator(), Template() with { Name = new string('a', TemplateRules.NameMaxLength) }));
    }

    [Fact]
    public void A_very_short_template_is_refused()
    {
        Assert.True(Fails(new SaveTemplateRequestValidator(), Template() with { Body = "Pay your fee." }, "Body"));
    }

    [Fact]
    public void A_template_body_has_a_limit()
    {
        Assert.True(Fails(new SaveTemplateRequestValidator(), Template() with { Body = new string('a', TemplateRules.BodyMaxLength + 1) }, "Body"));
        Assert.True(Passes(new SaveTemplateRequestValidator(), Template() with { Body = new string('a', TemplateRules.BodyMaxLength) }));
    }

    [Theory]
    [InlineData("Hello [Student name, your fee is due on the first of the month.")]
    [InlineData("Hello Student name], your fee is due on the first of the month.")]
    [InlineData("Hello [Student [name]], your fee is due on the first of the month.")]
    public void Brackets_that_do_not_pair_up_are_refused(string body)
    {
        Assert.True(Fails(new SaveTemplateRequestValidator(), Template() with { Body = body }, "Body"));
    }

    [Fact]
    public void A_variable_we_cannot_fill_is_refused_and_named()
    {
        var result = new SaveTemplateRequestValidator().Validate(Template() with { Body = "Hello [Student name], your [Colour] fee is due on [Due date]." });

        var failure = Assert.Single(result.Errors);
        Assert.Equal("Body", failure.PropertyName);
        Assert.Contains("[Colour]", failure.ErrorMessage);
    }

    [Fact]
    public void Every_unknown_variable_gets_its_own_message()
    {
        var result = new SaveTemplateRequestValidator().Validate(Template() with { Body = "Hello [Parent name] about [Colour] in your child's fee payment." });

        Assert.Equal(2, result.Errors.Count);
    }

    // ---- Campaigns ----

    private static CreateCampaignRequest Campaign() => new()
    {
        Name = "Fee reminder for overdue students",
        TemplateId = MessagingTestData.TemplateId,
        Audience = AudienceKeys.OverdueFees,
        When = CampaignTimings.Now,
    };

    [Fact]
    public void A_complete_campaign_passes()
    {
        Assert.True(Passes(new CreateCampaignRequestValidator(), Campaign()));
    }

    [Theory]
    [InlineData("overdue-fees")]
    [InlineData("all-students")]
    [InlineData("batch:3f2c1d0e-8a4b-4c6d-9e7f-0a1b2c3d4e5f")]
    public void A_campaign_may_go_to_a_fixed_group_or_one_batch(string audience)
    {
        Assert.True(Passes(new CreateCampaignRequestValidator(), Campaign() with { Audience = audience }));
    }

    [Theory]
    [InlineData("")]
    [InlineData("everyone")]
    [InlineData("group:overdue")]
    [InlineData("batch:nope")]
    public void A_campaign_needs_a_group_from_the_list(string audience)
    {
        Assert.True(Fails(new CreateCampaignRequestValidator(), Campaign() with { Audience = audience }, "Audience"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    public void A_campaign_name_needs_three_letters(string name)
    {
        Assert.True(Fails(new CreateCampaignRequestValidator(), Campaign() with { Name = name }, "Name"));
    }

    [Fact]
    public void A_campaign_name_has_a_limit()
    {
        Assert.True(Fails(new CreateCampaignRequestValidator(), Campaign() with { Name = new string('a', 81) }, "Name"));
        Assert.True(Passes(new CreateCampaignRequestValidator(), Campaign() with { Name = new string('a', 80) }));
    }

    [Fact]
    public void A_campaign_needs_a_template()
    {
        Assert.True(Fails(new CreateCampaignRequestValidator(), Campaign() with { TemplateId = Guid.Empty }, "TemplateId"));
    }

    [Theory]
    [InlineData("now", true)]
    [InlineData("later", true)]
    [InlineData("draft", true)]
    [InlineData("", false)]
    [InlineData("tomorrow", false)]
    public void A_campaign_goes_out_now_later_or_stays_a_draft(string when, bool valid)
    {
        Assert.Equal(valid, Passes(new CreateCampaignRequestValidator(), Campaign() with { When = when }));
    }

    // ---- A message to one lead ----

    [Fact]
    public void A_message_to_a_lead_needs_a_template()
    {
        Assert.True(Passes(new SendLeadWhatsAppRequestValidator(), new SendLeadWhatsAppRequest { TemplateId = MessagingTestData.TemplateId }));
        Assert.True(Fails(new SendLeadWhatsAppRequestValidator(), new SendLeadWhatsAppRequest { TemplateId = Guid.Empty }, "TemplateId"));
    }
}

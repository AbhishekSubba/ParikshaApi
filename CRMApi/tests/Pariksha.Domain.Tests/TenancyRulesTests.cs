using Pariksha.Domain.Tenancy;

namespace Pariksha.Domain.Tests;

public sealed class TenancyRulesTests
{
    [Theory]
    [InlineData("kota-classes", true)]
    [InlineData("abc", true)]
    [InlineData("pune2026", true)]
    [InlineData("ab", false)]
    [InlineData("-abc", false)]
    [InlineData("abc-", false)]
    [InlineData("Kota", false)]
    [InlineData("kota classes", false)]
    [InlineData("kota--classes", false)]
    [InlineData("kota_classes", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Slug_shape(string? slug, bool expected)
    {
        Assert.Equal(expected, SlugRules.IsValid(slug));
    }

    [Fact]
    public void A_slug_of_forty_characters_is_allowed_and_forty_one_is_not()
    {
        Assert.True(SlugRules.IsValid(new string('a', 40)));
        Assert.False(SlugRules.IsValid(new string('a', 41)));
    }

    [Theory]
    [InlineData("admin", true)]
    [InlineData("api", true)]
    [InlineData("hangfire", true)]
    [InlineData("kota-classes", false)]
    public void Reserved_slugs(string slug, bool expected)
    {
        Assert.Equal(expected, SlugRules.IsReserved(slug));
    }

    [Theory]
    [InlineData("27ABCDE1234F1Z5", true)]
    [InlineData("08AAACR5055K1Z8", true)]
    [InlineData("27abcde1234f1z5", false)]
    [InlineData("27ABCDE1234F1X5", false)]
    [InlineData("27ABCDE1234F1Z", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Gstin_shape(string? gstin, bool expected)
    {
        Assert.Equal(expected, GstRules.IsValidGstin(gstin));
    }

    [Theory]
    [InlineData("08", true)]
    [InlineData("27", true)]
    [InlineData("8", false)]
    [InlineData("AB", false)]
    [InlineData("123", false)]
    [InlineData(null, false)]
    public void State_code_shape(string? code, bool expected)
    {
        Assert.Equal(expected, GstRules.IsValidStateCode(code));
    }

    [Fact]
    public void The_first_two_digits_of_a_gstin_must_match_the_state()
    {
        Assert.True(GstRules.GstinMatchesState("27ABCDE1234F1Z5", "27"));
        Assert.False(GstRules.GstinMatchesState("27ABCDE1234F1Z5", "08"));
    }

    [Theory]
    [InlineData("trial", true)]
    [InlineData("active", true)]
    [InlineData("suspended", false)]
    [InlineData(null, false)]
    public void Only_trial_and_active_institutes_can_sign_in(string? status, bool expected)
    {
        Assert.Equal(expected, TenantStatuses.CanSignIn(status));
    }
}

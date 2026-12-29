using Pariksha.Domain.Identity;

namespace Pariksha.Domain.Tests;

public sealed class EmailNormalizerTests
{
    [Theory]
    [InlineData("  Neha.Verma@Gmail.com ", "neha.verma@gmail.com", "nehaverma@gmail.com")]
    [InlineData("john.doe+exam@gmail.com", "john.doe+exam@gmail.com", "johndoe@gmail.com")]
    [InlineData("J.O.H.N@googlemail.com", "j.o.h.n@googlemail.com", "john@gmail.com")]
    [InlineData("Anita.Choudhury@Pariksha-Demo.in", "anita.choudhury@pariksha-demo.in", "anita.choudhury@pariksha-demo.in")]
    [InlineData("a.b+tag@school.in", "a.b+tag@school.in", "a.b+tag@school.in")]
    public void Normalizes_the_email_and_builds_the_comparison_key(string input, string expectedEmail, string expectedKey)
    {
        var ok = EmailNormalizer.TryNormalize(input, out var email, out var key);

        Assert.True(ok);
        Assert.Equal(expectedEmail, email);
        Assert.Equal(expectedKey, key);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("plainaddress")]
    [InlineData("@gmail.com")]
    [InlineData("someone@")]
    [InlineData("some one@gmail.com")]
    [InlineData("+tag@gmail.com")]
    [InlineData("...@gmail.com")]
    public void Rejects_values_that_are_not_email_addresses(string? input)
    {
        var ok = EmailNormalizer.TryNormalize(input, out var email, out var key);

        Assert.False(ok);
        Assert.Equal(string.Empty, email);
        Assert.Equal(string.Empty, key);
    }

    [Fact]
    public void Two_spellings_of_one_gmail_mailbox_share_a_key()
    {
        EmailNormalizer.TryNormalize("Priya.Sharma+jee@gmail.com", out _, out var first);
        EmailNormalizer.TryNormalize("priyasharma@googlemail.com", out _, out var second);

        Assert.Equal(first, second);
    }
}

using System.Text;
using Pariksha.Domain.Teaching;

namespace Pariksha.Domain.Tests;

public sealed class DegreeDocumentTests
{
    [Fact]
    public void The_type_comes_from_the_first_bytes()
    {
        Assert.Equal("application/pdf", DegreeDocument.DetectType("%PDF-1.7 ..."u8));
        Assert.Equal("image/jpeg", DegreeDocument.DetectType([0xFF, 0xD8, 0xFF, 0xE0]));
        Assert.Equal("image/png", DegreeDocument.DetectType([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("%PDF")]
    [InlineData("<html><script>alert(1)</script>")]
    [InlineData(" %PDF-1.7")]
    [InlineData("MZ")]
    [InlineData("PK")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg'/>")]
    public void Anything_else_is_refused(string content)
    {
        Assert.Null(DegreeDocument.DetectType(Encoding.UTF8.GetBytes(content)));
    }

    [Theory]
    [InlineData("My Degree.pdf", "application/pdf", "My Degree.pdf")]
    [InlineData("degree.exe", "application/pdf", "degree.pdf")]
    [InlineData("..\\..\\windows\\system32\\evil.pdf", "application/pdf", "evil.pdf")]
    [InlineData("../../etc/passwd", "image/png", "passwd.png")]
    [InlineData("a\"b\r\nSet-Cookie: x.jpg", "image/jpeg", "a_b__Set-Cookie_ x.jpg")]
    [InlineData("...", "image/png", "degree.png")]
    [InlineData(null, "application/pdf", "degree.pdf")]
    public void The_name_is_made_safe_and_gets_the_right_ending(string? name, string type, string expected)
    {
        Assert.Equal(expected, DegreeDocument.SafeFileName(name, type));
    }

    [Fact]
    public void A_very_long_name_is_cut()
    {
        var name = DegreeDocument.SafeFileName(new string('x', 500) + ".pdf", "application/pdf");

        Assert.Equal(DegreeDocument.MaxFileNameLength, name.Length);
        Assert.EndsWith(".pdf", name);
    }
}

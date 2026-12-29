using Ganss.Xss;
using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Content;

/// <summary>
/// Keeps the formatting the editor can make and nothing else. The list is the same as the React app's
/// toSafeHtml: paragraphs, line breaks, bold, italic, underline, sub and superscript, lists, code, and the
/// span that holds a formula. No attribute survives except the formula's data-latex, so no link, picture,
/// style, class or event handler can reach a student.
/// </summary>
public sealed class RichTextSanitizer : IRichTextSanitizer
{
    private static readonly string[] Tags =
    [
        "p", "br", "b", "strong", "i", "em", "u", "sub", "sup", "span", "ul", "ol", "li", "code",
    ];

    private readonly HtmlSanitizer _sanitizer;

    public RichTextSanitizer()
    {
        _sanitizer = new HtmlSanitizer();
        _sanitizer.AllowedTags.Clear();
        foreach (var tag in Tags)
        {
            _sanitizer.AllowedTags.Add(tag);
        }

        _sanitizer.AllowedAttributes.Clear();
        _sanitizer.AllowedAttributes.Add("data-latex");
        _sanitizer.AllowDataAttributes = false;
        _sanitizer.AllowedSchemes.Clear();
        _sanitizer.AllowedCssProperties.Clear();
        _sanitizer.AllowedClasses.Clear();

        // Text pasted from Word sits inside tags such as div and font. Remove the tag, keep the words.
        _sanitizer.KeepChildNodes = true;
    }

    public string Sanitize(string? html) =>
        string.IsNullOrWhiteSpace(html) ? string.Empty : _sanitizer.Sanitize(html);
}

namespace Pariksha.Application.Abstractions;

/// <summary>
/// Cleans HTML from the editor before it is stored, because students will see it. Only a short list of tags
/// is kept (the same list as the React app's toSafeHtml) and every attribute is dropped, except the
/// data-latex of a formula.
/// </summary>
public interface IRichTextSanitizer
{
    string Sanitize(string? html);
}

namespace Pariksha.Domain.Teaching;

/// <summary>
/// The rules for the degree a teacher hands in. What a file is, is decided by its own first bytes. The name and the type the browser sends
/// are only what somebody claims, so they are never trusted.
/// </summary>
public static class DegreeDocument
{
    public const int MaxMegabytes = 5;
    public const int MaxBytes = MaxMegabytes * 1024 * 1024;
    public const int MaxFileNameLength = 120;

    private static readonly byte[] PdfStart = "%PDF-"u8.ToArray();
    private static readonly byte[] JpegStart = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngStart = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>application/pdf, image/jpeg or image/png, or null when the file is none of them.</summary>
    public static string? DetectType(ReadOnlySpan<byte> content) =>
        content.StartsWith(PdfStart) ? "application/pdf"
        : content.StartsWith(JpegStart) ? "image/jpeg"
        : content.StartsWith(PngStart) ? "image/png"
        : null;

    /// <summary>
    /// A name that is safe to store and to put in a download: the last part of a path, letters, digits and a few signs only, and the ending
    /// that belongs to what the file really is.
    /// </summary>
    public static string SafeFileName(string? name, string contentType)
    {
        var ending = contentType switch { "application/pdf" => ".pdf", "image/jpeg" => ".jpg", _ => ".png" };
        var last = (name ?? string.Empty).Replace('\\', '/').Split('/')[^1];
        var dot = last.LastIndexOf('.');
        var stem = dot > 0 ? last[..dot] : last;
        var clean = new string(stem.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or ' ' ? c : '_').ToArray()).Trim(' ', '_');
        if (clean.Length == 0)
        {
            clean = "degree";
        }

        return clean[..Math.Min(clean.Length, MaxFileNameLength - ending.Length)] + ending;
    }
}

public static class ApplicationStatuses
{
    public const string Pending = "pending";
    public const string Approved = "approved";
    public const string Rejected = "rejected";

    public static bool IsValid(string? value) => value is Pending or Approved or Rejected;
}

/// <summary>A person's own latest application. From fn_teacher_applications_mine.</summary>
public sealed class MyApplicationRecord
{
    public Guid Id { get; init; }
    public string Qualification { get; init; } = string.Empty;
    public string SubjectsText { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? DecisionNote { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? DecidedAt { get; init; }
}

/// <summary>An application as the staff page lists it. From fn_teacher_applications_list. It names the document but never holds it.</summary>
public sealed class ApplicationRecord
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Qualification { get; init; } = string.Empty;
    public string SubjectsText { get; init; } = string.Empty;
    public string Experience { get; init; } = string.Empty;
    public string? Phone { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? DecisionNote { get; init; }
    public string DecidedByName { get; init; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? DecidedAt { get; init; }
    public string FileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = string.Empty;
    public int FileSize { get; init; }
}

/// <summary>The document itself. From fn_teacher_applications_document.</summary>
public sealed class DocumentRecord
{
    public string FileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = string.Empty;
    public byte[] Content { get; init; } = [];
}

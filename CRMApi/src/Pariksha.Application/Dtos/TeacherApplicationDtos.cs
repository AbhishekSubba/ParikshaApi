using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

/// <summary>POST /me/teacher-application, the fields around the file.</summary>
public sealed record ApplyAsTeacherRequest
{
    /// <summary>The highest degree, for example "M.Sc. Physics".</summary>
    public string Qualification { get; init; } = string.Empty;

    /// <summary>What the person teaches, in their own words.</summary>
    public string Subjects { get; init; } = string.Empty;

    public string? Experience { get; init; }
    public string? Phone { get; init; }
}

/// <summary>What the person sees about their own application.</summary>
public sealed record MyTeacherApplicationDto
{
    /// <summary>none, pending, approved or rejected.</summary>
    public string Status { get; init; } = "none";

    public string Qualification { get; init; } = string.Empty;
    public string Subjects { get; init; } = string.Empty;

    /// <summary>Why it was rejected.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; init; }

    public DateTimeOffset? AppliedAt { get; init; }
    public DateTimeOffset? DecidedAt { get; init; }
}

/// <summary>An application on the staff page. The document is named here and opened with its own call.</summary>
public sealed record TeacherApplicationDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Qualification { get; init; } = string.Empty;
    public string Subjects { get; init; } = string.Empty;
    public string Experience { get; init; } = string.Empty;
    public string? Phone { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? Note { get; init; }
    public string DecidedBy { get; init; } = string.Empty;
    public DateTimeOffset AppliedAt { get; init; }
    public DateTimeOffset? DecidedAt { get; init; }
    public string FileName { get; init; } = string.Empty;
    public string FileType { get; init; } = string.Empty;
    public int FileSize { get; init; }
}

public sealed record ApproveTeacherRequest
{
    /// <summary>The subjects the teacher may make tests of. They can be changed later on the staff page.</summary>
    public IReadOnlyList<Guid> SubjectIds { get; init; } = [];
}

public sealed record RejectTeacherRequest
{
    /// <summary>The person reads this.</summary>
    public string Note { get; init; } = string.Empty;
}

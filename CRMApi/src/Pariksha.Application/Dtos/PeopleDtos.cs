using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

// Batches and students, for the admin screens. The shapes of the React app's Batch, BatchDetail, Student and StudentPage.

/// <summary>A class group. The same shape as the React app's Batch.</summary>
public record BatchDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;

    /// <summary>jee, neet, upsc, ssc or banking.</summary>
    public string Exam { get; init; } = string.Empty;

    public string Schedule { get; init; } = string.Empty;
    public string TeacherName { get; init; } = string.Empty;
    public int SeatsFilled { get; init; }
    public int Seats { get; init; }
    public decimal FeePerStudent { get; init; }
    public DateOnly StartsOn { get; init; }

    /// <summary>Percent of classes attended, over the batch.</summary>
    public decimal AvgAttendance { get; init; }

    public decimal AvgPercentile { get; init; }
}

public sealed record BatchSeriesDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
}

public sealed record BatchStudentDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public DateOnly JoinedOn { get; init; }
}

/// <summary>GET /admin/batches/{id}</summary>
public sealed record BatchDetailDto : BatchDto
{
    public IReadOnlyList<BatchSeriesDto> Series { get; init; } = [];
    public IReadOnlyList<BatchStudentDto> RecentStudents { get; init; } = [];
}

public sealed record BatchListDto
{
    public IReadOnlyList<BatchDto> Items { get; init; } = [];

    /// <summary>The seats taken in every batch together.</summary>
    public int TotalStudents { get; init; }
}

/// <summary>POST /admin/batches</summary>
public sealed record CreateBatchRequest
{
    public string Name { get; init; } = string.Empty;
    public string Exam { get; init; } = string.Empty;
    public string Schedule { get; init; } = string.Empty;
    public DateOnly? StartsOn { get; init; }
    public string TeacherName { get; init; } = string.Empty;
    public int Seats { get; init; }
    public decimal FeePerStudent { get; init; }

    /// <summary>The series every student of this batch gets while they are in it.</summary>
    public IReadOnlyList<Guid> SeriesIds { get; init; } = [];
}

/// <summary>POST /admin/batches/{id}/students: Gmail addresses of students who are already on the list.</summary>
public sealed record AddStudentsToBatchRequest
{
    public IReadOnlyList<string> Emails { get; init; } = [];
}

public sealed record AddStudentsToBatchResult
{
    public int Added { get; init; }

    /// <summary>Emails that are not on the student list. Add them as students first.</summary>
    public IReadOnlyList<string> NotFound { get; init; } = [];

    /// <summary>Emails that were already in this batch.</summary>
    public IReadOnlyList<string> AlreadyInBatch { get; init; } = [];
}

/// <summary>A row of the students table. The same shape as the React app's Student.</summary>
public sealed record StudentDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public Guid? BatchId { get; init; }
    public string? BatchName { get; init; }
    public IReadOnlyList<string> SeriesNames { get; init; } = [];
    public int TestsTaken { get; init; }
    public decimal? AvgPercentile { get; init; }
    public DateTimeOffset? LastActiveAt { get; init; }

    /// <summary>active, invited (has not signed in yet) or inactive (disabled).</summary>
    public string Status { get; init; } = string.Empty;
}

public sealed record StudentTotalsDto
{
    public int Students { get; init; }
    public int ActiveLast7Days { get; init; }
}

/// <summary>GET /admin/students. A page of students, the totals for the whole institute and the cities to filter by.</summary>
public sealed record StudentPageDto
{
    public IReadOnlyList<StudentDto> Items { get; init; } = [];
    public long Total { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public StudentTotalsDto Totals { get; init; } = new();
    public IReadOnlyList<string> Cities { get; init; } = [];
}

/// <summary>The query string of GET /admin/students and /admin/students/export.</summary>
public sealed class StudentQuery
{
    public Guid? BatchId { get; set; }
    public Guid? SeriesId { get; set; }
    public string? City { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }

    /// <summary>name, city, testsTaken, avgPercentile or lastActiveAt.</summary>
    public string? Sort { get; set; }

    /// <summary>asc or desc.</summary>
    public string? Order { get; set; }

    public int? Page { get; set; }
    public int? PageSize { get; set; }
}

/// <summary>POST /admin/students</summary>
public sealed record AddStudentRequest
{
    public string Name { get; init; } = string.Empty;

    /// <summary>The Gmail address the student signs in with.</summary>
    public string Email { get; init; } = string.Empty;

    public string? Phone { get; init; }
    public string? City { get; init; }

    /// <summary>Null for a student who is not in a batch and only takes tests online.</summary>
    public Guid? BatchId { get; init; }

    public IReadOnlyList<Guid> SeriesIds { get; init; } = [];
}

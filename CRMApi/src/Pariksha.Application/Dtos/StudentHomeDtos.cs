using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

// The shapes below are the ones in the React app's types/student.ts.

/// <summary>A test as the student's screens list it.</summary>
public sealed record StudentTestDto
{
    public Guid Id { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? SeriesId { get; init; }

    /// <summary>Short series name shown before the test name, for example "JEE Main 2027".</summary>
    public string SeriesLabel { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    /// <summary>full, sectional or chapter.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>upcoming, live, in-progress or completed.</summary>
    public string Status { get; init; } = string.Empty;

    public DateTimeOffset? OpensAt { get; init; }
    public int DurationMinutes { get; init; }
    public decimal TotalMarks { get; init; }

    /// <summary>Set when the student has started or finished the test.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? AttemptId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Score { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Percentile { get; init; }
}

public sealed record NextTestDto
{
    public string Name { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset? OpensAt { get; init; }
}

public sealed record EnrolledSeriesDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public int CompletedTests { get; init; }
    public int TotalTests { get; init; }

    /// <summary>The last day of the subscription, in India time.</summary>
    public DateOnly ValidTill { get; init; }

    /// <summary>Null until the student has finished a test of this series with a visible result.</summary>
    public decimal? AvgPercentile { get; init; }

    /// <summary>The next test to take. Null when every test is done.</summary>
    public NextTestDto? Next { get; init; }
}

public sealed record DashboardResumeDto
{
    public Guid AttemptId { get; init; }
    public Guid TestId { get; init; }
    public string TestName { get; init; } = string.Empty;
    public int Answered { get; init; }
    public int TotalQuestions { get; init; }
    public int MinutesLeft { get; init; }
}

public sealed record PercentilePointDto
{
    /// <summary>For example "T7".</summary>
    public string Label { get; init; } = string.Empty;

    public decimal Value { get; init; }
}

public sealed record StudentStatsDto
{
    public int TestsTaken { get; init; }

    /// <summary>Null until the first test with a visible result.</summary>
    public decimal? AvgPercentile { get; init; }

    public int DayStreak { get; init; }
}

public sealed record StudentDashboardDto
{
    public StudentTestDto? NextTest { get; init; }
    public DashboardResumeDto? Resume { get; init; }
    public StudentStatsDto Stats { get; init; } = new();
    public IReadOnlyList<PercentilePointDto> PercentileTrend { get; init; } = [];

    /// <summary>The last point minus the one before it. Null with fewer than two points.</summary>
    public decimal? PercentileChange { get; init; }

    public IReadOnlyList<EnrolledSeriesDto> Series { get; init; } = [];
}

/// <summary>A question the student saved. Text only: the full question with its maths is in the result screen.</summary>
public sealed record BookmarkDto
{
    public Guid Id { get; init; }
    public Guid QuestionId { get; init; }
    public string Subject { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;
    public string StemPreview { get; init; } = string.Empty;

    /// <summary>For example "Full Test 07 · Q14".</summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>correct, wrong or skipped. A partly right answer reads as wrong.</summary>
    public string Outcome { get; init; } = string.Empty;

    /// <summary>Plain text.</summary>
    public string CorrectAnswer { get; init; } = string.Empty;

    public string Solution { get; init; } = string.Empty;
}

public sealed record AddBookmarkRequest
{
    public Guid AttemptId { get; init; }
    public Guid QuestionId { get; init; }
}

public sealed record StudentPreferencesDto
{
    /// <summary>en or hi.</summary>
    public string QuestionLanguage { get; init; } = "en";

    public bool WhatsappReminders { get; init; }
    public bool ShowNameOnLeaderboard { get; init; }
    public bool WeeklyEmail { get; init; }
}

public sealed record StudentProfileDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public string? BatchName { get; init; }
    public StudentPreferencesDto Preferences { get; init; } = new();
}

/// <summary>PATCH /me/preferences. A choice left out stays as it was.</summary>
public sealed record UpdatePreferencesRequest
{
    public string? QuestionLanguage { get; init; }
    public bool? WhatsappReminders { get; init; }
    public bool? ShowNameOnLeaderboard { get; init; }
    public bool? WeeklyEmail { get; init; }
}

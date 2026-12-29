using Pariksha.Domain.Results;

namespace Pariksha.Application.Abstractions;

/// <summary>What the student's own screens read: the home page, the series and tests lists, and the profile.</summary>
public interface IStudentHomeRepository
{
    Task<IReadOnlyList<StudentSeriesRecord>> GetSeriesAsync(Guid tenantId, Guid studentId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Tests the student can see: the tests of the series held, the free ones, and any the student sat. Pass a series to look at one.</summary>
    Task<IReadOnlyList<StudentTestRecord>> GetTestsAsync(Guid tenantId, Guid studentId, Guid? seriesId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<PercentilePointRecord>> GetPercentilesAsync(Guid tenantId, Guid studentId, CancellationToken cancellationToken);

    Task<RunningAttemptRecord?> GetRunningAsync(Guid tenantId, Guid studentId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>The India-time days since a moment on which the student submitted a test.</summary>
    Task<IReadOnlyList<DateOnly>> GetActiveDaysAsync(Guid tenantId, Guid studentId, DateTimeOffset since, CancellationToken cancellationToken);

    Task<StudentProfileRecord?> GetProfileAsync(Guid tenantId, Guid studentId, CancellationToken cancellationToken);

    /// <summary>A null choice stays as it was. Returns how many students changed: 0 or 1.</summary>
    Task<int> UpdatePreferencesAsync(
        Guid tenantId,
        Guid studentId,
        string? questionLanguage,
        bool? whatsappReminders,
        bool? showNameOnLeaderboard,
        bool? weeklyEmail,
        CancellationToken cancellationToken);
}

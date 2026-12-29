using Pariksha.Application.Abstractions;
using Pariksha.Domain.Results;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class StudentHomeRepository : IStudentHomeRepository
{
    private readonly IDbExecutor _db;

    public StudentHomeRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<IReadOnlyList<StudentSeriesRecord>> GetSeriesAsync(Guid tenantId, Guid studentId, DateTimeOffset now, CancellationToken cancellationToken) =>
        _db.QueryAsync<StudentSeriesRecord>(
            DbScope.ForTenant(tenantId),
            "fn_me_series_subscriptions",
            new { tenantId, studentId, now },
            cancellationToken);

    public Task<IReadOnlyList<StudentTestRecord>> GetTestsAsync(Guid tenantId, Guid studentId, Guid? seriesId, DateTimeOffset now, CancellationToken cancellationToken) =>
        _db.QueryAsync<StudentTestRecord>(
            DbScope.ForTenant(tenantId),
            "fn_me_tests",
            new { tenantId, studentId, seriesId, now },
            cancellationToken);

    public Task<IReadOnlyList<PercentilePointRecord>> GetPercentilesAsync(Guid tenantId, Guid studentId, CancellationToken cancellationToken) =>
        _db.QueryAsync<PercentilePointRecord>(
            DbScope.ForTenant(tenantId),
            "fn_me_percentiles",
            new { tenantId, studentId },
            cancellationToken);

    public Task<RunningAttemptRecord?> GetRunningAsync(Guid tenantId, Guid studentId, DateTimeOffset now, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<RunningAttemptRecord>(
            DbScope.ForTenant(tenantId),
            "fn_me_running",
            new { tenantId, studentId, now },
            cancellationToken);

    public async Task<IReadOnlyList<DateOnly>> GetActiveDaysAsync(Guid tenantId, Guid studentId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        var rows = await _db.QueryAsync<ActiveDayRow>(
            DbScope.ForTenant(tenantId),
            "fn_me_active_days",
            new { tenantId, studentId, since },
            cancellationToken);

        return rows.Select(row => row.Day).ToList();
    }

    public Task<StudentProfileRecord?> GetProfileAsync(Guid tenantId, Guid studentId, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<StudentProfileRecord>(
            DbScope.ForTenant(tenantId),
            "fn_profile_get",
            new { tenantId, studentId },
            cancellationToken);

    public Task<int> UpdatePreferencesAsync(
        Guid tenantId,
        Guid studentId,
        string? questionLanguage,
        bool? whatsappReminders,
        bool? showNameOnLeaderboard,
        bool? weeklyEmail,
        CancellationToken cancellationToken) =>
        _db.ScalarAsync<int>(
            DbScope.ForTenant(tenantId),
            "fn_profile_update_preferences",
            new { tenantId, studentId, questionLanguage, whatsappReminders, showNameOnLeaderboard, weeklyEmail },
            cancellationToken);
}

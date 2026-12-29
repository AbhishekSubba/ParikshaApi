namespace Pariksha.Application.Abstractions;

/// <summary>
/// A short-lived copy of what the leaderboard screens read. A leaderboard is read far more often than it changes, and
/// it changes only when someone's attempt is scored, so each test has a version number: a copy is stored under the
/// version it was made at, and scoring an attempt raises the version, which leaves every older copy unreachable.
/// If the cache is down, or empty, the screen is served from the database. A cache must never fail a request.
/// </summary>
public interface IResultsCache
{
    Task<string?> GetAsync(string key, CancellationToken cancellationToken);

    Task SetAsync(string key, string value, TimeSpan timeToLive, CancellationToken cancellationToken);

    /// <summary>The current version of a test's results. 0 before anything was scored, and 0 when the cache cannot say.</summary>
    Task<long> GetVersionAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken);

    /// <summary>Makes every copy stored for this test stale.</summary>
    Task BumpVersionAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken);
}

/// <summary>Tells the browsers that have a leaderboard open that it changed, so they read it again.</summary>
public interface IResultsNotifier
{
    Task LeaderboardChangedAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken);
}

/// <summary>
/// Scores attempts again in the background: after an answer key was corrected (one question, every test that uses it),
/// or when an admin asks for one test to be scored again. That touches thousands of attempts, which does not belong
/// inside one web request. Returns false when nothing could be queued (background jobs are switched off, or the queue
/// failed): the caller then does the work itself.
/// </summary>
public interface IRescoreScheduler
{
    /// <param name="tenantId">The institute.</param>
    /// <param name="testId">Score every attempt of this test again, or null.</param>
    /// <param name="questionId">Score every attempt on a test that uses this question again, or null.</param>
    /// <param name="correctionId">The correction to report progress to, or null.</param>
    bool TryEnqueue(Guid tenantId, Guid? testId, Guid? questionId, Guid? correctionId);
}

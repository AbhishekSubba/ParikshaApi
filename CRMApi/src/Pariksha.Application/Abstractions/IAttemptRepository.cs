using Pariksha.Domain.Attempts;

namespace Pariksha.Application.Abstractions;

/// <summary>An answer as it is written to the database. Seq is the optional number the browser gave the save.</summary>
public sealed record AnswerWrite(
    Guid QuestionId,
    IReadOnlyList<string> SelectedKeys,
    string NumericText,
    string Status,
    int TimeSpentSeconds,
    long? Seq);

/// <summary>
/// Everything about attempts that lives in the database. The time is always passed in, from the one clock the
/// service uses, so the database never has a second opinion about what "now" is.
/// </summary>
public interface IAttemptRepository
{
    Task<AttemptBriefRecord?> GetBriefAsync(Guid tenantId, Guid testId, Guid studentId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<BriefSectionRecord>> GetBriefSectionsAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MarkingRecord>> GetMarkingAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken);

    Task<StartRow> StartAsync(Guid tenantId, Guid testId, Guid studentId, string language, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>One attempt. Pass the student to see only their own, or null for a system call.</summary>
    Task<AttemptRecord?> GetAsync(Guid tenantId, Guid attemptId, Guid? studentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PaperRow>> GetPaperAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken);

    Task<IReadOnlyList<SavedAnswerRecord>> GetAnswersAsync(Guid tenantId, Guid attemptId, CancellationToken cancellationToken);

    Task<SaveRow> SaveAnswersAsync(
        Guid tenantId,
        Guid attemptId,
        Guid studentId,
        IReadOnlyList<AnswerWrite> answers,
        int tabSwitchCount,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    /// <summary>Submits an attempt. Safe to call twice: the second call changes nothing and says so in NewlySubmitted.</summary>
    Task<SubmitRow> SubmitAsync(
        Guid tenantId,
        Guid attemptId,
        Guid? studentId,
        IReadOnlyList<AnswerWrite> answers,
        int tabSwitchCount,
        string reason,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    /// <summary>Attempts still running after their deadline and grace. Looks across institutes.</summary>
    Task<IReadOnlyList<ExpiredAttemptRecord>> GetExpiredAsync(DateTimeOffset now, int limit, CancellationToken cancellationToken);
}

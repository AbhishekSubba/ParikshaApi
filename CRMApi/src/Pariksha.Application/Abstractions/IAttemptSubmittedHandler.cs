namespace Pariksha.Application.Abstractions;

/// <summary>An attempt has just been submitted, by the student, by the clock, or by the tab-switch limit.</summary>
public sealed record AttemptSubmitted(
    Guid TenantId,
    Guid AttemptId,
    Guid TestId,
    Guid StudentId,
    DateTimeOffset SubmittedAt);

/// <summary>
/// Something that must happen after an attempt is submitted. Module 5 adds one that scores the attempt. It runs
/// once for each submit, after the submit is saved, and a failure in it does not undo the submit.
/// </summary>
public interface IAttemptSubmittedHandler
{
    Task HandleAsync(AttemptSubmitted attempt, CancellationToken cancellationToken);
}

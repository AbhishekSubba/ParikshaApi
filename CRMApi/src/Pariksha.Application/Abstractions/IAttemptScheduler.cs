namespace Pariksha.Application.Abstractions;

/// <summary>
/// Arranges for an attempt to be submitted when its time is up, even if the student's browser is gone. The
/// per-minute sweep is the safety net behind it, so a scheduler that fails costs a minute, not an attempt.
/// </summary>
public interface IAttemptScheduler
{
    void ScheduleAutoSubmit(Guid tenantId, Guid attemptId, DateTimeOffset runAt);
}

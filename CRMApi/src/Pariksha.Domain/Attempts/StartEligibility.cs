using Pariksha.Domain.Assessment;

namespace Pariksha.Domain.Attempts;

/// <summary>Whether the Start button works, and if not, the reason the instructions screen gives.</summary>
public sealed record StartDecision(bool CanStart, string Reason);

/// <summary>
/// Puts the pieces together for one student and one test: a running attempt, the window and entitlement (from
/// <see cref="TestAccessRules"/>), the attempts used and the questions the test holds.
/// </summary>
public static class StartEligibility
{
    public static StartDecision Decide(bool hasRunningAttempt, AccessDenial denial, int attemptsUsed, int maxAttempts, int questionCount)
    {
        // A sitting that has begun can always be picked up again, even if the window has closed or the
        // subscription has ended since. The clock is the only thing that ends it.
        if (hasRunningAttempt)
        {
            return new StartDecision(true, StartReasons.Ok);
        }

        if (denial == AccessDenial.NotFound)
        {
            return new StartDecision(false, StartReasons.NotFound);
        }

        // Someone who has used every attempt is told so, rather than that the window has closed.
        if (attemptsUsed >= maxAttempts)
        {
            return new StartDecision(false, StartReasons.LimitReached);
        }

        return denial switch
        {
            AccessDenial.NotOpenYet => new StartDecision(false, StartReasons.NotOpenYet),
            AccessDenial.WindowClosed => new StartDecision(false, StartReasons.Closed),
            AccessDenial.NotEntitled => new StartDecision(false, StartReasons.NotEntitled),
            _ when questionCount <= 0 => new StartDecision(false, StartReasons.NoQuestions),
            _ => new StartDecision(true, StartReasons.Ok),
        };
    }
}

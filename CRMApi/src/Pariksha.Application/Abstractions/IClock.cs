namespace Pariksha.Application.Abstractions;

/// <summary>The current time in UTC. Tests replace it so they can move time.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

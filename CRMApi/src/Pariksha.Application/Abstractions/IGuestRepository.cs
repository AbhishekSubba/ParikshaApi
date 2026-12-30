namespace Pariksha.Application.Abstractions;

/// <summary>A browser that has not signed in. From fn_guests_open.</summary>
public sealed class GuestRecord
{
    public Guid UserId { get; init; }

    /// <summary>True when the browser had no key we know, so this visitor was just made.</summary>
    public bool IsNew { get; init; }

    /// <summary>How many different papers this browser has started.</summary>
    public int Used { get; init; }

    public int PaperLimit { get; init; }
}

public interface IGuestRepository
{
    /// <summary>Finds the visitor behind a key's hash, or makes a new one with the other hash.</summary>
    Task<GuestRecord> OpenAsync(Guid tenantId, byte[]? keyHash, Guid newId, byte[] newKeyHash, string? ipAddress, DateTimeOffset now, CancellationToken cancellationToken);
}

namespace Pariksha.Application.Common;

/// <summary>Where a request came from. Stored with a refresh token so a person can see their sessions later.</summary>
public sealed record ClientInfo(string? IpAddress, string? UserAgent)
{
    public static ClientInfo Unknown { get; } = new(null, null);
}

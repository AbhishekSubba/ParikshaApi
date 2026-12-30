namespace Pariksha.Application.Dtos;

/// <summary>POST /guest/session. Key is the one an earlier call gave this browser, or null the first time.</summary>
public sealed record GuestSessionRequest
{
    public string? Key { get; init; }
}

/// <summary>What a browser needs to take previous-year papers without signing in.</summary>
public sealed record GuestSessionDto
{
    /// <summary>The browser keeps this and sends it next time, so it stays the same visitor.</summary>
    public string Key { get; init; } = string.Empty;

    public string AccessToken { get; init; } = string.Empty;
    public DateTimeOffset AccessTokenExpiresAt { get; init; }

    /// <summary>How many different papers this browser has started.</summary>
    public int Used { get; init; }

    /// <summary>How many it may start before it has to sign in.</summary>
    public int Limit { get; init; }
}

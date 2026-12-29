namespace Pariksha.Application.Dtos;

/// <summary>POST /auth/google</summary>
public sealed record GoogleSignInRequest(string IdToken);

/// <summary>POST /auth/refresh and POST /auth/logout</summary>
public sealed record RefreshTokenRequest(string RefreshToken);

/// <summary>The same shape as the React app's User.</summary>
public sealed record UserDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;

    /// <summary>superadmin, admin, teacher, counsellor, accounts or student.</summary>
    public string Role { get; init; } = string.Empty;

    public string? Phone { get; init; }
    public string? City { get; init; }
    public string? AvatarUrl { get; init; }

    /// <summary>Shown under the name, for example "Teacher · Physics".</summary>
    public string? RoleLabel { get; init; }

    /// <summary>Students only. Filled in once batches exist (Module 6).</summary>
    public string? BatchName { get; init; }

    /// <summary>The institute slug. Null for a SuperAdmin.</summary>
    public string? TenantSlug { get; init; }
}

/// <summary>The React app's Session, plus the refresh token and expiry times.</summary>
public sealed record SessionDto
{
    public UserDto User { get; init; } = new();
    public DateTimeOffset IssuedAt { get; init; }
    public string AccessToken { get; init; } = string.Empty;
    public DateTimeOffset AccessTokenExpiresAt { get; init; }
    public string RefreshToken { get; init; } = string.Empty;
    public DateTimeOffset RefreshTokenExpiresAt { get; init; }
}

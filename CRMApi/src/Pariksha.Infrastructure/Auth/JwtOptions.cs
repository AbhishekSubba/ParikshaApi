namespace Pariksha.Infrastructure.Auth;

/// <summary>
/// Bound from the "Jwt" section. SigningKey is a secret: set it with the environment variable
/// Jwt__SigningKey or dotnet user-secrets, at least 32 characters.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public const int MinimumKeyLength = 32;

    public string Issuer { get; set; } = "pariksha-api";

    public string Audience { get; set; } = "pariksha-app";

    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 30;
}

namespace Pariksha.Domain.Identity;

/// <summary>
/// A user together with what sign-in needs to know about their institute. One row from
/// fn_auth_find_login_account or fn_auth_get_account.
/// </summary>
public sealed class UserAccount
{
    public Guid Id { get; init; }

    /// <summary>The platform's own row. Null only for a SuperAdmin made before that row existed.</summary>
    public Guid? TenantId { get; init; }

    public string Email { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string? Phone { get; init; }
    public string? AvatarUrl { get; init; }
    public string Role { get; init; } = string.Empty;
    public string Status { get; init; } = UserStatuses.Invited;

    /// <summary>Set the first time the person signs in with Google.</summary>
    public string? GoogleSubject { get; init; }

    public DateTimeOffset? LastLoginAt { get; init; }
    public string PreferredLanguage { get; init; } = "en";
    public string? TenantSlug { get; init; }
    public string? TenantName { get; init; }
    public string? TenantStatus { get; init; }

    /// <summary>
    /// The platform's own row, as the sign-in routines return it. Everybody belongs to it and it cannot be suspended, so an
    /// account that comes with one is always allowed by the institute checks.
    /// </summary>
    public Guid PlatformId
    {
        init
        {
            TenantId = value;
            TenantStatus = Tenancy.TenantStatuses.Active;
        }
    }

    public string? PlatformSlug { init => TenantSlug = value; }
    public string? PlatformName { init => TenantName = value; }

    /// <summary>Staff only: what they look after, for example "Physics".</summary>
    public string? Area { get; init; }

    /// <summary>Students only.</summary>
    public string? City { get; init; }

    public bool IsSuperAdmin => Role == Roles.SuperAdmin;
}

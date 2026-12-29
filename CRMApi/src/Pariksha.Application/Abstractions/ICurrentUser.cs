namespace Pariksha.Application.Abstractions;

/// <summary>The person making this request, read from the access token.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    Guid? UserId { get; }

    /// <summary>Null for a SuperAdmin and for anonymous requests.</summary>
    Guid? TenantId { get; }

    /// <summary>The stored role name, for example "InstituteAdmin".</summary>
    string? Role { get; }
}

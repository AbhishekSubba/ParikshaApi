namespace Pariksha.Application.Abstractions;

/// <summary>
/// The institute this request is about. Signed-in requests take it from the access token. Public
/// requests, such as the login page, take it from the X-Tenant header. Null when neither is present.
/// </summary>
public interface ITenantContext
{
    Guid? TenantId { get; }

    string? Slug { get; }
}

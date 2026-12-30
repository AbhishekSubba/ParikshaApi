namespace Pariksha.Application.Abstractions;

/// <summary>
/// The institute this request is about. Signed-in requests take it from the access token. Public
/// requests, such as the login page, get the one platform row. Null when that row is not there yet.
/// </summary>
public interface ITenantContext
{
    Guid? TenantId { get; }

    string? Slug { get; }
}

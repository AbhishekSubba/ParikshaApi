using Pariksha.Application.Abstractions;

namespace Pariksha.Api.Http;

/// <summary>Filled in once per request by the tenant middleware.</summary>
public sealed class TenantContext : ITenantContext
{
    public Guid? TenantId { get; private set; }

    public string? Slug { get; private set; }

    public void Set(Guid tenantId, string? slug)
    {
        TenantId = tenantId;
        Slug = slug;
    }
}

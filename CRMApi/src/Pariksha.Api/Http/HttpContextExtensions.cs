using Pariksha.Application.Common;

namespace Pariksha.Api.Http;

public static class HttpContextExtensions
{
    /// <summary>Where the request came from, in a form PostgreSQL's inet type accepts.</summary>
    public static ClientInfo GetClientInfo(this HttpContext context)
    {
        string? address = null;
        var ip = context.Connection.RemoteIpAddress;
        if (ip is not null)
        {
            if (ip.IsIPv4MappedToIPv6)
            {
                ip = ip.MapToIPv4();
            }

            address = ip.ToString();

            // A link-local IPv6 address carries a zone like "%eth0". inet cannot store that.
            var zone = address.IndexOf('%', StringComparison.Ordinal);
            if (zone >= 0)
            {
                address = address[..zone];
            }
        }

        var userAgent = context.Request.Headers.UserAgent.ToString();
        return new ClientInfo(address, string.IsNullOrWhiteSpace(userAgent) ? null : userAgent);
    }
}

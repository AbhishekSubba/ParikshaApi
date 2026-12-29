namespace Pariksha.Infrastructure.Caching;

internal static class ResultsCacheKeys
{
    public static string Version(string prefix, Guid tenantId, Guid testId) =>
        $"{prefix}:results:ver:{tenantId:N}:{testId:N}";

    public static string Entry(string prefix, string key) => $"{prefix}:results:{key}";
}

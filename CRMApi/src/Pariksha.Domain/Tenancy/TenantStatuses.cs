namespace Pariksha.Domain.Tenancy;

public static class TenantStatuses
{
    public const string Trial = "trial";
    public const string Active = "active";
    public const string Suspended = "suspended";

    public static readonly IReadOnlyList<string> All = [Trial, Active, Suspended];

    public static bool IsKnown(string? status) => status is not null && All.Contains(status);

    /// <summary>A suspended institute cannot sign in. Trial and active can.</summary>
    public static bool CanSignIn(string? status) => status is Trial or Active;
}

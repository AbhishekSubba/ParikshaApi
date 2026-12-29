namespace Pariksha.Domain.Identity;

public static class UserStatuses
{
    /// <summary>Added by an admin, has not signed in yet.</summary>
    public const string Invited = "invited";
    public const string Active = "active";
    public const string Disabled = "disabled";
}

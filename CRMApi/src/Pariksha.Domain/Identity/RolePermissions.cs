namespace Pariksha.Domain.Identity;

/// <summary>
/// The permission table. It mirrors the "byRole" table in the React app, so the menu a person sees
/// and the calls the API allows can never disagree. The SuperAdmin holds all of
/// them, and a few things on top that only that role may do (see the platform controllers).
/// </summary>
public static class RolePermissions
{
    private static readonly IReadOnlyList<string> None = [];

    private static readonly Dictionary<string, IReadOnlyList<string>> ByRole = new(StringComparer.Ordinal)
    {
        [Roles.SuperAdmin] = Permissions.All,
        [Roles.Student] = None,
        [Roles.Applicant] = None,
        [Roles.Teacher] = [Permissions.ViewStudents, Permissions.EditQuestions, Permissions.PublishTests],
        [Roles.Counsellor] = [Permissions.ViewStudents, Permissions.ViewLeads, Permissions.EditLeads, Permissions.SendWhatsApp],
        [Roles.Accounts] = [Permissions.ViewStudents, Permissions.CollectFees, Permissions.SeeRevenue],
        [Roles.Admin] = Permissions.All,
    };

    public static IReadOnlyList<string> For(string? role) =>
        role is not null && ByRole.TryGetValue(role, out var permissions) ? permissions : None;

    public static bool Has(string? role, string permission) => For(role).Contains(permission);
}

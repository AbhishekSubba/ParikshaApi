namespace Pariksha.Domain.Identity;

/// <summary>
/// The React app calls the roles admin, teacher, counsellor, accounts and student. The database and
/// the JWT use the longer names in <see cref="Roles"/>. This class is the one place that translates.
/// </summary>
public static class ClientRoles
{
    public const string SuperAdmin = "superadmin";
    public const string Admin = "admin";
    public const string Teacher = "teacher";
    public const string Counsellor = "counsellor";
    public const string Accounts = "accounts";
    public const string Student = "student";
    public const string Applicant = "applicant";

    /// <summary>The roles the staff screen offers. Same order as the React app.</summary>
    public static readonly IReadOnlyList<string> Staff = [Admin, Teacher, Counsellor, Accounts];

    public static string ToClient(string role) => role switch
    {
        Roles.SuperAdmin => SuperAdmin,
        Roles.Admin => Admin,
        Roles.Teacher => Teacher,
        Roles.Counsellor => Counsellor,
        Roles.Accounts => Accounts,
        Roles.Student => Student,
        Roles.Applicant => Applicant,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown role."),
    };

    /// <summary>Turns a client staff role into the stored role. Returns false for anything else, including "student".</summary>
    public static bool TryToStaffRole(string? clientRole, out string role)
    {
        switch (clientRole)
        {
            case Admin: role = Roles.Admin; return true;
            case Teacher: role = Roles.Teacher; return true;
            case Counsellor: role = Roles.Counsellor; return true;
            case Accounts: role = Roles.Accounts; return true;
            default: role = string.Empty; return false;
        }
    }

    /// <summary>The line shown under a person's name, for example "Teacher · Physics".</summary>
    public static string Label(string role, string? area)
    {
        var name = role switch
        {
            Roles.SuperAdmin => "Super admin",
            Roles.Admin => "Admin",
            Roles.Teacher => "Teacher",
            Roles.Counsellor => "Counsellor",
            Roles.Accounts => "Accounts",
            Roles.Student => "Student",
            Roles.Applicant => "Teacher applicant",
            _ => role,
        };

        // Only teachers get their area in the label, like the React demo.
        return role == Roles.Teacher && !string.IsNullOrWhiteSpace(area) ? $"{name} · {area}" : name;
    }
}

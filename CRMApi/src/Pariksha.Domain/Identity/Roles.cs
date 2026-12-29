namespace Pariksha.Domain.Identity;

/// <summary>The six roles. The names are stored in users.role and inside the JWT "role" claim.</summary>
public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string InstituteAdmin = "InstituteAdmin";
    public const string Teacher = "Teacher";
    public const string Counsellor = "Counsellor";
    public const string Accounts = "Accounts";
    public const string Student = "Student";

    /// <summary>The staff roles as one comma-separated text, for [Authorize(Roles = Roles.StaffList)].</summary>
    public const string StaffList = InstituteAdmin + "," + Teacher + "," + Counsellor + "," + Accounts;

    /// <summary>Everyone who works at an institute and can be invited from the staff screen.</summary>
    public static readonly IReadOnlyList<string> Staff = [InstituteAdmin, Teacher, Counsellor, Accounts];

    public static readonly IReadOnlyList<string> All = [SuperAdmin, InstituteAdmin, Teacher, Counsellor, Accounts, Student];

    public static bool IsStaff(string? role) => role is not null && Staff.Contains(role);

    public static bool IsKnown(string? role) => role is not null && All.Contains(role);
}

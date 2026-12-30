namespace Pariksha.Domain.Identity;

/// <summary>
/// The six roles a person can have, highest first, then Applicant and Guest, which are only stages on the way. The names are stored in users.role and inside the JWT "role" claim.
/// </summary>
public static class Roles
{
    /// <summary>The platform owner. Holds every permission, and is the only one who may add, change or remove an Admin.</summary>
    public const string SuperAdmin = "SuperAdmin";

    /// <summary>Runs the platform day to day: verifies tests, and manages teachers, counsellors, accounts and students.</summary>
    public const string Admin = "Admin";
    public const string Teacher = "Teacher";
    public const string Counsellor = "Counsellor";
    public const string Accounts = "Accounts";
    public const string Student = "Student";

    /// <summary>
    /// Someone who applied to teach and waits for an answer. Holds no permission and sees no test: only their own application. An Admin
    /// makes them a Teacher, or a Student again.
    /// </summary>
    public const string Applicant = "Applicant";

    /// <summary>
    /// Not a person's role: a browser that takes previous-year papers without signing in. Nobody can be given it, and it opens nothing
    /// but the exam screen and its result.
    /// </summary>
    public const string Guest = "Guest";

    /// <summary>The Admin and everyone above, for [Authorize(Roles = Roles.AdminList)].</summary>
    public const string AdminList = SuperAdmin + "," + Admin;

    /// <summary>Who may sit a test, for [Authorize(Roles = Roles.TestTakerList)].</summary>
    public const string TestTakerList = Student + "," + Guest;

    /// <summary>The staff roles as one comma-separated text, for [Authorize(Roles = Roles.StaffList)].</summary>
    public const string StaffList = SuperAdmin + "," + Admin + "," + Teacher + "," + Counsellor + "," + Accounts;

    /// <summary>Everyone who can be added on the staff screen. The SuperAdmin is not one of them.</summary>
    public static readonly IReadOnlyList<string> Staff = [Admin, Teacher, Counsellor, Accounts];

    public static readonly IReadOnlyList<string> All = [SuperAdmin, Admin, Teacher, Counsellor, Accounts, Student, Applicant];

    public static bool IsStaff(string? role) => role is not null && Staff.Contains(role);

    /// <summary>The Admin or the SuperAdmin.</summary>
    public static bool IsAdmin(string? role) => role is Admin or SuperAdmin;

    public static bool IsKnown(string? role) => role is not null && All.Contains(role);
}

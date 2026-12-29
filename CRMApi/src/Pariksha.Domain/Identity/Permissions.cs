namespace Pariksha.Domain.Identity;

/// <summary>What a role may do. The names are the same as in the React app's src/lib/permissions.ts.</summary>
public static class Permissions
{
    public const string ViewStudents = "view-students";
    public const string EditQuestions = "edit-questions";
    public const string PublishTests = "publish-tests";
    public const string ViewLeads = "view-leads";
    public const string EditLeads = "edit-leads";
    public const string CollectFees = "collect-fees";
    public const string SeeRevenue = "see-revenue";
    public const string SendWhatsApp = "send-whatsapp";
    public const string ManageStaff = "manage-staff";

    /// <summary>In the order the React app lists them.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        ViewStudents, EditQuestions, PublishTests, ViewLeads, EditLeads, CollectFees, SeeRevenue, SendWhatsApp, ManageStaff,
    ];
}

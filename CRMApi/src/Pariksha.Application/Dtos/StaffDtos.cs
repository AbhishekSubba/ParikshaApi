namespace Pariksha.Application.Dtos;

/// <summary>The same shape as the React app's StaffMember.</summary>
public sealed record StaffMemberDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;

    /// <summary>admin, teacher, counsellor or accounts.</summary>
    public string Role { get; init; } = string.Empty;

    /// <summary>What they look after, for example "Physics · JEE Pune".</summary>
    public string Area { get; init; } = string.Empty;

    /// <summary>Null for someone who was invited and has not signed in yet.</summary>
    public DateTimeOffset? LastActiveAt { get; init; }

    /// <summary>True for the person who is signed in.</summary>
    public bool IsYou { get; init; }
}

/// <summary>POST /crm/staff</summary>
public sealed record InviteStaffRequest(string Name, string Email, string Role, string Area);

/// <summary>PUT /crm/staff/{id}</summary>
public sealed record UpdateStaffRequest(string Role, string Area);

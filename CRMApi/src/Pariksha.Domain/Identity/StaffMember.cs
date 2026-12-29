namespace Pariksha.Domain.Identity;

/// <summary>One person on the staff list. Filled from fn_staff_list and fn_staff_get.</summary>
public sealed class StaffMember
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public string Status { get; init; } = UserStatuses.Invited;
    public string Area { get; init; } = string.Empty;
    public DateTimeOffset? LastLoginAt { get; init; }
}

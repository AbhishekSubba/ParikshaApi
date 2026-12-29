using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

/// <summary>GET /admin/audit and GET /platform/audit. Every field is optional.</summary>
public sealed class AuditQuery
{
    public Guid? ActorId { get; set; }

    /// <summary>What was done, as the start of the name: "admin-staff" finds admin-staff.create and admin-staff.update.</summary>
    public string? Action { get; set; }

    /// <summary>The kind of record it worked on, for example "admin-staff".</summary>
    public string? EntityType { get; set; }

    public Guid? EntityId { get; set; }

    /// <summary>The first day, "2026-12-01", in Indian time.</summary>
    public DateOnly? From { get; set; }

    /// <summary>The last day, inclusive.</summary>
    public DateOnly? To { get; set; }

    public int? Page { get; set; }
    public int? PageSize { get; set; }
}

/// <summary>One line of the audit log.</summary>
public sealed record AuditEntryDto
{
    public Guid Id { get; init; }
    public DateTimeOffset At { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ActorId { get; init; }

    public string ActorName { get; init; } = string.Empty;
    public string ActorRole { get; init; } = string.Empty;

    /// <summary>"admin-staff.create".</summary>
    public string Action { get; init; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EntityType { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? EntityId { get; init; }

    public string Method { get; init; } = string.Empty;

    /// <summary>The route as written in the code, "api/v1/admin/staff/{id}". Never the real address, so no search text is kept.</summary>
    public string Path { get; init; } = string.Empty;

    public int StatusCode { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Ip { get; init; }
}

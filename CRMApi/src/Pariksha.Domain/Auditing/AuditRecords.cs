namespace Pariksha.Domain.Auditing;

/// <summary>A row of the audit log. From fn_audit_list.</summary>
public sealed class AuditRecord
{
    public long Total { get; init; }
    public Guid Id { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public Guid? ActorId { get; init; }
    public string ActorName { get; init; } = string.Empty;
    public string ActorRole { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string? EntityType { get; init; }
    public Guid? EntityId { get; init; }
    public string Method { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;
    public int StatusCode { get; init; }
    public string? Ip { get; init; }
}

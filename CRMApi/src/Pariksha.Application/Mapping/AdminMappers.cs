using Pariksha.Application.Dtos;
using Pariksha.Domain.Auditing;

namespace Pariksha.Application.Mapping;

/// <summary>Records from the database into what the React app reads (Module 8).</summary>
public static class AdminMappers
{
    public static AuditEntryDto ToDto(this AuditRecord row) => new()
    {
        Id = row.Id,
        At = row.CreatedAt,
        ActorId = row.ActorId,
        ActorName = row.ActorName,
        ActorRole = row.ActorRole,
        Action = row.Action,
        EntityType = row.EntityType,
        EntityId = row.EntityId,
        Method = row.Method,
        Path = row.Path,
        StatusCode = row.StatusCode,
        Ip = row.Ip,
    };
}

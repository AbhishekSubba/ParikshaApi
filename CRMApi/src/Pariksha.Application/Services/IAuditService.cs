using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>What the API tells the audit log about a request that has been answered. No body, no query string, no token.</summary>
public sealed record AuditedRequest(
    string Method,
    string PathTemplate,
    int StatusCode,
    string Controller,
    string Action,
    Guid? EntityId,
    ClientInfo Client);

/// <summary>Who did what and when: written for staff actions that worked, read by the institute's admin (or the platform owner).</summary>
public interface IAuditService
{
    /// <summary>
    /// Writes the request down if the rules say so. It never throws and never fails the request: a problem is logged and the log row is
    /// lost. The log is best effort and at most once.
    /// </summary>
    Task RecordAsync(AuditedRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the rows of every institute that are older than the retention. Zero days keeps everything. Returns how many rows went; a very
    /// large backlog is finished by the next run.
    /// </summary>
    Task<int> CleanupAsync(int retentionDays, CancellationToken cancellationToken);

    /// <summary>The institute's log. For the platform owner, who has no institute, the platform's own log.</summary>
    Task<Result<PagedResult<AuditEntryDto>>> ListAsync(AuditQuery query, CancellationToken cancellationToken);
}

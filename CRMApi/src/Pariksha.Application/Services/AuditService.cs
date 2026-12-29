using FluentValidation;
using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Auditing;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Services;

public sealed class AuditService : IAuditService
{
    /// <summary>Rows deleted in one call of the database, and the most calls of one cleanup (so one run is at most 100,000 rows).</summary>
    private const int CleanupBatch = 5000;
    private const int MaxCleanupRounds = 20;

    private readonly IAuditRepository _audit;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<AuditQuery> _queryValidator;
    private readonly ILogger<AuditService> _logger;

    public AuditService(
        IAuditRepository audit,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<AuditQuery> queryValidator,
        ILogger<AuditService> logger)
    {
        _audit = audit;
        _currentUser = currentUser;
        _clock = clock;
        _queryValidator = queryValidator;
        _logger = logger;
    }

    public async Task RecordAsync(AuditedRequest request, CancellationToken cancellationToken)
    {
        try
        {
            if (!_currentUser.IsAuthenticated
                || _currentUser.UserId is not { } actorId
                || _currentUser.Role is not { } role
                || !AuditRules.ShouldRecord(request.Method, request.StatusCode, role, request.Controller, request.Action))
            {
                return;
            }

            // Staff belong to an institute. The platform owner belongs to none, and that is the only person without one.
            var tenantId = _currentUser.TenantId;
            if (tenantId is null && role != Roles.SuperAdmin)
            {
                return;
            }

            await _audit.RecordAsync(
                new AuditEntry(
                    tenantId,
                    actorId,
                    role,
                    AuditRules.ActionName(request.Controller, request.Action),
                    AuditRules.Kebab(request.Controller),
                    request.EntityId,
                    request.Method.ToUpperInvariant(),
                    request.PathTemplate,
                    request.StatusCode,
                    request.Client.IpAddress,
                    request.Client.UserAgent),
                cancellationToken);
        }
        catch (Exception exception)
        {
            // The work itself has already been done. A lost log row is a smaller harm than an error for the person.
            _logger.LogWarning(
                exception,
                "Could not write the audit log for {Method} {Controller}.{Action}. The request itself succeeded.",
                request.Method,
                request.Controller,
                request.Action);
        }
    }

    public async Task<Result<PagedResult<AuditEntryDto>>> ListAsync(AuditQuery query, CancellationToken cancellationToken)
    {
        // The institute's admin sees the institute's log. The platform owner has no institute and sees the platform's own.
        var tenantId = _currentUser.TenantId;
        if (tenantId is null && _currentUser.Role != Roles.SuperAdmin)
        {
            return Errors.TenantRequired;
        }

        query ??= new AuditQuery();
        if (await _queryValidator.CheckAsync(query, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var (page, pageSize, offset) = Paging.Normalize(query.Page, query.PageSize);
        var filter = new AuditFilter(
            query.ActorId,
            Clean(query.Action),
            Clean(query.EntityType),
            query.EntityId,
            query.From is { } from ? IndiaTime.StartOf(from) : null,
            query.To is { } to ? IndiaTime.StartOf(to.AddDays(1)) : null,
            offset,
            pageSize);

        var rows = await _audit.ListAsync(tenantId, filter, cancellationToken);
        return new PagedResult<AuditEntryDto>(rows.Select(row => row.ToDto()).ToList(), rows.Count > 0 ? rows[0].Total : 0, page, pageSize);
    }

    public async Task<int> CleanupAsync(int retentionDays, CancellationToken cancellationToken)
    {
        if (retentionDays <= 0)
        {
            // Zero means: keep every row.
            return 0;
        }

        var cutoff = _clock.UtcNow.AddDays(-retentionDays);
        var total = 0;
        for (var round = 0; round < MaxCleanupRounds; round++)
        {
            var gone = await _audit.CleanupAsync(cutoff, CleanupBatch, cancellationToken);
            total += gone;
            if (gone < CleanupBatch)
            {
                break;
            }
        }

        return total;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

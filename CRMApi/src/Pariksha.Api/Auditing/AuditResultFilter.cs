using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Pariksha.Api.Http;
using Pariksha.Application.Services;
using Pariksha.Domain.Auditing;

namespace Pariksha.Api.Auditing;

/// <summary>
/// Writes staff actions into the audit log, after the answer has been sent. It is a result filter because only then is the status code
/// known. What it records, and what it leaves out, is decided by <see cref="AuditRules"/>; it stores no request body, no query string
/// and no token. If writing fails, the person still gets their answer (the log is best effort).
/// </summary>
public sealed class AuditResultFilter : IAsyncResultFilter
{
    // The row is written even when the browser has gone away, but never holds up a worker for long.
    private static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(5);

    private readonly IAuditService _audit;

    public AuditResultFilter(IAuditService audit)
    {
        _audit = audit;
    }

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        var executed = await next();

        // The answer failed half way: nothing was done that anyone saw.
        if (executed.Exception is not null || context.ActionDescriptor is not ControllerActionDescriptor descriptor)
        {
            return;
        }

        var http = context.HttpContext;
        var method = http.Request.Method;

        // The cheap check first: most requests are reads, and a read is not written down.
        if (!AuditRules.IsWrite(method) && !AuditRules.IsSensitiveRead(method, descriptor.ActionName))
        {
            return;
        }

        var routeValues = context.RouteData.Values.Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value?.ToString()));
        var request = new AuditedRequest(
            method,
            AuditRules.CleanTemplate(descriptor.AttributeRouteInfo?.Template),
            http.Response.StatusCode,
            descriptor.ControllerName,
            descriptor.ActionName,
            AuditRules.PickEntityId(routeValues),
            http.GetClientInfo());

        using var timeout = new CancellationTokenSource(WriteTimeout);
        await _audit.RecordAsync(request, timeout.Token);
    }
}

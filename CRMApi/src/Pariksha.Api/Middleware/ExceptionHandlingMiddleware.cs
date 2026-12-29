using Pariksha.Api.Http;
using Pariksha.Application.Common;
using Pariksha.Domain.Content;

namespace Pariksha.Api.Middleware;

/// <summary>
/// The last safety net. Expected failures are Results and never reach here. Anything that does is a
/// bug or an outage: log it with its trace id and tell the caller nothing about the inside.
/// </summary>
public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The caller closed the connection. Nobody is waiting for an answer.
            context.Response.StatusCode = 499;
        }
        catch (BadHttpRequestException exception) when (!context.Response.HasStarted)
        {
            // The request itself could not be read. The only one a person can cause is a file that is too big.
            var error = exception.StatusCode == StatusCodes.Status413PayloadTooLarge
                ? Errors.FileTooLarge(ImportLimits.MaxFileMegabytes)
                : new Error("BAD_REQUEST", "We could not read this request.", ErrorType.BadRequest);

            context.Response.Clear();
            await ApiErrors.WriteAsync(context, error);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unhandled exception for {Method} {Path} (trace {TraceId}).", context.Request.Method, context.Request.Path, context.TraceIdentifier);

            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new ApiError(
                "SERVER_ERROR",
                "Something went wrong on our side. Please try again.",
                null,
                context.TraceIdentifier));
        }
    }
}

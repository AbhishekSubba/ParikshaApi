using Microsoft.AspNetCore.Mvc.ModelBinding;
using Pariksha.Application.Common;

namespace Pariksha.Api.Http;

public static class ApiErrors
{
    public static int StatusCode(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status422UnprocessableEntity,
        ErrorType.BadRequest => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.PayloadTooLarge => StatusCodes.Status413PayloadTooLarge,
        ErrorType.UnsupportedMediaType => StatusCodes.Status415UnsupportedMediaType,
        ErrorType.BadGateway => StatusCodes.Status502BadGateway,
        _ => StatusCodes.Status500InternalServerError,
    };

    public static ApiError From(Error error, string traceId) => new(error.Code, error.Message, error.Details, traceId);

    /// <summary>Writes an error straight to the response. Used by middleware and authentication events.</summary>
    public static async Task WriteAsync(HttpContext context, Error error)
    {
        context.Response.StatusCode = StatusCode(error.Type);
        await context.Response.WriteAsJsonAsync(From(error, context.TraceIdentifier));
    }

    /// <summary>Turns the model binder's complaints (bad JSON, missing body) into the same error shape as everything else.</summary>
    public static Error FromModelState(ModelStateDictionary modelState)
    {
        var details = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var (key, entry) in modelState)
        {
            if (entry.Errors.Count == 0)
            {
                continue;
            }

            var field = FieldName(key);
            if (!details.TryGetValue(field, out var messages))
            {
                messages = [];
                details[field] = messages;
            }

            foreach (var modelError in entry.Errors)
            {
                // Hide serializer internals. They help nobody on a form.
                messages.Add(string.IsNullOrWhiteSpace(modelError.ErrorMessage) || modelError.ErrorMessage.Contains("JSON", StringComparison.Ordinal)
                    ? "This value is not valid."
                    : modelError.ErrorMessage);
            }
        }

        var result = details.ToDictionary(pair => pair.Key, pair => pair.Value.Distinct().ToArray());
        return Errors.Validation(result);
    }

    private static string FieldName(string key)
    {
        var name = key.TrimStart('$', '.');
        if (name.Length == 0)
        {
            return "request";
        }

        return char.ToLowerInvariant(name[0]) + name[1..];
    }
}

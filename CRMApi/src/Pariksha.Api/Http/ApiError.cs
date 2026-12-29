namespace Pariksha.Api.Http;

/// <summary>The error body. The same shape as the React app's ApiErrorBody, plus the trace id for support.</summary>
public sealed record ApiError(
    string Code,
    string Message,
    IReadOnlyDictionary<string, string[]>? Details = null,
    string? TraceId = null);

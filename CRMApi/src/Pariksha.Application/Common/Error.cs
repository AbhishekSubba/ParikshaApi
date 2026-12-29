namespace Pariksha.Application.Common;

/// <summary>How the API turns an error into an HTTP status.</summary>
public enum ErrorType
{
    /// <summary>422. The request was understood but a value is not acceptable.</summary>
    Validation,

    /// <summary>400. The request itself is wrong, for example a missing tenant.</summary>
    BadRequest,

    /// <summary>401. Not signed in, or the credential is not valid.</summary>
    Unauthorized,

    /// <summary>403. Signed in, but not allowed.</summary>
    Forbidden,

    /// <summary>404.</summary>
    NotFound,

    /// <summary>409. The request clashes with the current state.</summary>
    Conflict,

    /// <summary>413. An uploaded file is bigger than the limit.</summary>
    PayloadTooLarge,

    /// <summary>415. An uploaded file is not a type we read.</summary>
    UnsupportedMediaType,

    /// <summary>502. A service we depend on, such as Razorpay, refused or failed.</summary>
    BadGateway,
}

/// <summary>
/// An expected failure. Code is stable and upper snake case, because the React app switches on it.
/// Details maps a field name to its messages, like the React app's ApiErrorBody.
/// </summary>
public sealed record Error(
    string Code,
    string Message,
    ErrorType Type,
    IReadOnlyDictionary<string, string[]>? Details = null);

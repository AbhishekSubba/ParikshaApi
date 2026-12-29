namespace Pariksha.Infrastructure.Persistence;

/// <summary>
/// The one way into the database. A repository names a stored function or procedure and lists its arguments; the executor
/// builds the call, runs it in its own transaction after telling PostgreSQL which institute the call belongs to, and
/// reads the result. No repository holds SQL text, opens a connection or touches Dapper.
///
/// The routine is the name of a function or procedure from the database scripts, for example "fn_batches_list" or
/// "sp_auth_record_login". The arguments are an object whose property names match the routine's arguments, for example
/// new { tenantId, batchId }. See RoutineCallBuilder for how the names are matched.
/// </summary>
public interface IDbExecutor
{
    /// <summary>Calls a function and returns every row it gives back. One column maps to a single value such as a string or a Guid.</summary>
    Task<IReadOnlyList<T>> QueryAsync<T>(DbScope scope, string routine, object? arguments, CancellationToken cancellationToken);

    /// <summary>Calls a function and returns its first row, or the default when it gives none.</summary>
    Task<T?> QueryFirstOrDefaultAsync<T>(DbScope scope, string routine, object? arguments, CancellationToken cancellationToken);

    /// <summary>Calls a procedure (CALL), or a function whose result is not needed.</summary>
    Task ExecuteAsync(DbScope scope, string routine, object? arguments, CancellationToken cancellationToken);

    /// <summary>Calls a function that returns one value, such as fn_staff_remove, and returns it.</summary>
    Task<T> ScalarAsync<T>(DbScope scope, string routine, object? arguments, CancellationToken cancellationToken);
}

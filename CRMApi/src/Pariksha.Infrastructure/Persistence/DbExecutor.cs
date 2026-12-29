using System.Data.Common;
using Dapper;
using Npgsql;

namespace Pariksha.Infrastructure.Persistence;

/// <summary>
/// The only class that runs anything against the database. Repositories call it by routine name; it looks the routine
/// up in the list the database gives (fn_db_routines), builds the call (RoutineCallBuilder), opens a transaction, sets the
/// institute for row-level security (fn_app_set_context) and runs the call through Dapper.
/// </summary>
public sealed class DbExecutor : IDbExecutor
{
    // Two routines the executor needs before it can look anything up. Their arguments are fixed here instead of being read from the list.
    private static readonly RoutineSignature ListRoutines = new("fn_db_routines", false, true, [], [], 0);

    private static readonly RoutineSignature SetContext = new("fn_app_set_context", false, false, ["p_tenant_id", "p_platform"], ["text", "text"], 0);

    // PostgreSQL error 42883: no function with that name and those argument types. It means the routine scripts changed after the list was read.
    private const string UndefinedFunction = "42883";

    private readonly NpgsqlDataSource _dataSource;
    private readonly SemaphoreSlim _listGate = new(1, 1);
    private Dictionary<string, RoutineSignature>? _routines;

    public DbExecutor(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task<IReadOnlyList<T>> QueryAsync<T>(DbScope scope, string routine, object? arguments, CancellationToken cancellationToken)
    {
        var call = await PrepareAsync(routine, arguments, requireFunction: true, cancellationToken);
        return await RunAsync<IReadOnlyList<T>>(
            scope,
            async (connection, transaction) =>
            {
                var rows = await connection.QueryAsync<T>(Command(call, transaction, cancellationToken));
                return rows.ToList();
            },
            cancellationToken);
    }

    public async Task<T?> QueryFirstOrDefaultAsync<T>(DbScope scope, string routine, object? arguments, CancellationToken cancellationToken)
    {
        var call = await PrepareAsync(routine, arguments, requireFunction: true, cancellationToken);
        return await RunAsync<T?>(
            scope,
            (connection, transaction) => connection.QueryFirstOrDefaultAsync<T>(Command(call, transaction, cancellationToken)),
            cancellationToken);
    }

    public async Task ExecuteAsync(DbScope scope, string routine, object? arguments, CancellationToken cancellationToken)
    {
        var call = await PrepareAsync(routine, arguments, requireFunction: false, cancellationToken);
        await RunAsync<int>(
            scope,
            (connection, transaction) => connection.ExecuteAsync(Command(call, transaction, cancellationToken)),
            cancellationToken);
    }

    public async Task<T> ScalarAsync<T>(DbScope scope, string routine, object? arguments, CancellationToken cancellationToken)
    {
        var call = await PrepareAsync(routine, arguments, requireFunction: true, cancellationToken);
        var value = await RunAsync<T?>(
            scope,
            (connection, transaction) => connection.ExecuteScalarAsync<T>(Command(call, transaction, cancellationToken)),
            cancellationToken);

        return value!;
    }

    private async Task<RoutineCall> PrepareAsync(string routine, object? arguments, bool requireFunction, CancellationToken cancellationToken)
    {
        var signature = await FindRoutineAsync(routine, cancellationToken);
        if (requireFunction && signature.IsProcedure)
        {
            throw new InvalidOperationException($"{routine} is a procedure. A procedure returns no rows, so run it with ExecuteAsync.");
        }

        return RoutineCallBuilder.Build(signature, arguments);
    }

    private async ValueTask<RoutineSignature> FindRoutineAsync(string routine, CancellationToken cancellationToken)
    {
        var routines = _routines ?? await LoadRoutinesAsync(stale: null, cancellationToken);
        if (routines.TryGetValue(routine, out var found))
        {
            return found;
        }

        // The scripts may have been run again since the list was read, so look once more before giving up.
        routines = await LoadRoutinesAsync(routines, cancellationToken);
        return routines.TryGetValue(routine, out found)
            ? found
            : throw new InvalidOperationException($"The database has no routine named {routine}. Run database/install_all.sql (or database/03_routines.sql) on it.");
    }

    private async Task<Dictionary<string, RoutineSignature>> LoadRoutinesAsync(Dictionary<string, RoutineSignature>? stale, CancellationToken cancellationToken)
    {
        await _listGate.WaitAsync(cancellationToken);
        try
        {
            // Another request may have read the list while this one waited.
            if (_routines is { } current && !ReferenceEquals(current, stale))
            {
                return current;
            }

            var call = RoutineCallBuilder.Build(ListRoutines, null);
            var rows = await RunAsync<IReadOnlyList<RoutineRow>>(
                DbScope.Platform,
                async (connection, transaction) => (await connection.QueryAsync<RoutineRow>(Command(call, transaction, cancellationToken))).ToList(),
                cancellationToken);

            var loaded = new Dictionary<string, RoutineSignature>(rows.Count, StringComparer.Ordinal);
            foreach (var row in rows)
            {
                loaded[row.RoutineName] = new RoutineSignature(
                    row.RoutineName,
                    row.RoutineKind == "procedure",
                    row.ReturnsSet,
                    row.ArgNames,
                    row.ArgTypes,
                    row.FirstDefaultArg);
            }

            _routines = loaded;
            return loaded;
        }
        finally
        {
            _listGate.Release();
        }
    }

    private async Task<TResult> RunAsync<TResult>(
        DbScope scope,
        Func<DbConnection, DbTransaction, Task<TResult>> work,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

            // fn_app_set_context lasts until the transaction ends, so a pooled connection never carries one institute's setting into the next request.
            var context = RoutineCallBuilder.Build(
                SetContext,
                new
                {
                    tenantId = scope.TenantId?.ToString() ?? string.Empty,
                    platform = scope.IsPlatform ? "on" : "off",
                });
            await connection.ExecuteAsync(Command(context, transaction, cancellationToken));

            var result = await work(connection, transaction);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (PostgresException exception) when (exception.SqlState == UndefinedFunction)
        {
            // Read the list again on the next call.
            Volatile.Write(ref _routines, null);
            throw;
        }
    }

    private static CommandDefinition Command(RoutineCall call, DbTransaction transaction, CancellationToken cancellationToken)
    {
        var parameters = new DynamicParameters();
        foreach (var value in call.Values)
        {
            parameters.Add(value.Key, ParameterValues.ToDatabase(value.Value));
        }

        return new CommandDefinition(call.Sql, parameters, transaction, cancellationToken: cancellationToken);
    }

    /// <summary>One row of fn_db_routines(). Dapper fills it from the columns.</summary>
    internal sealed class RoutineRow
    {
        public string RoutineName { get; set; } = string.Empty;

        public string RoutineKind { get; set; } = string.Empty;

        public bool ReturnsSet { get; set; }

        public string[] ArgNames { get; set; } = [];

        public string[] ArgTypes { get; set; } = [];

        public int FirstDefaultArg { get; set; }
    }
}

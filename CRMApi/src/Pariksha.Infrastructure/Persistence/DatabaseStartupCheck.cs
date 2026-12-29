using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Pariksha.Infrastructure.Persistence;

/// <summary>
/// The first thing that runs when the API starts. The API no longer creates or changes the database: the tables, functions and
/// procedures come from the scripts in the database folder, which you run by hand. This check asks the database a question that
/// needs those scripts (fn_db_ping) and stops the start-up with a clear message when they are missing, instead of letting the
/// seeding and the first request fail with a confusing error.
///
/// A database that is not reachable yet (for example the container is still starting) is tried again for about 30 seconds.
/// </summary>
public sealed class DatabaseStartupCheck : IHostedService
{
    private const string InvalidPassword = "28P01";
    private const string InvalidCatalogName = "3D000";
    private const int Attempts = 15;
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(2);

    private readonly IDbExecutor _db;
    private readonly ILogger<DatabaseStartupCheck> _logger;

    public DatabaseStartupCheck(IDbExecutor db, ILogger<DatabaseStartupCheck> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await _db.ScalarAsync<int>(DbScope.Platform, "fn_db_ping", null, cancellationToken);
                return;
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("The database has no routine", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(NotInstalled, exception);
            }
            catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UndefinedFunction)
            {
                throw new InvalidOperationException(NotInstalled, exception);
            }
            catch (PostgresException exception) when (exception.SqlState == InvalidPassword)
            {
                // PostgreSQL gives this same answer when the login does not exist, so both are named. The password is never printed.
                throw new InvalidOperationException(
                    $"The database refused the login ({exception.MessageText}). Either the password in Database:ConnectionString is not the one " +
                    "set for that login, or the login does not exist because database/01_roles_and_schema.sql was not run on this PostgreSQL. " +
                    "To set the password again, run:  alter role pariksha_app with login password 'NEW_PASSWORD';  and put the same password " +
                    "in your user secrets (Visual Studio: right-click Pariksha.Api > Manage User Secrets). Use letters and digits only.",
                    exception);
            }
            catch (PostgresException exception) when (exception.SqlState == InvalidCatalogName)
            {
                throw new InvalidOperationException(
                    $"The database named in Database:ConnectionString does not exist ({exception.MessageText}). Create it with  create database pariksha;  " +
                    "then run database/install_all.sql on it (see database/README.md).",
                    exception);
            }
            catch (Exception exception) when (exception is NpgsqlException or System.Net.Sockets.SocketException or TimeoutException
                                              && exception is not PostgresException
                                              && attempt < Attempts)
            {
                _logger.LogWarning("The database is not reachable yet ({Reason}). Attempt {Attempt} of {Attempts}.", exception.Message, attempt, Attempts);
                await Task.Delay(Delay, cancellationToken);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private const string NotInstalled =
        "The database has no Pariksha functions and procedures yet. Run database/install_all.sql on it (see database/README.md), then start the API again.";
}

namespace Pariksha.Infrastructure.Persistence;

/// <summary>
/// Bound from the "Database" section. Set the value with an environment variable
/// (Database__ConnectionString) or dotnet user-secrets. Never put it in a file in git.
/// The tables, functions and procedures are created by the scripts in the database folder, run by hand.
/// </summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>The role the API runs as (pariksha_app). It cannot change the schema.</summary>
    public string ConnectionString { get; set; } = string.Empty;
}

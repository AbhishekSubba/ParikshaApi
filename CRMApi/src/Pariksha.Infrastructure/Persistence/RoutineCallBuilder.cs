using System.Collections.Concurrent;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Pariksha.Infrastructure.Persistence;

/// <summary>A statement for one routine and the values for its @parameters.</summary>
internal sealed record RoutineCall(string Sql, IReadOnlyList<KeyValuePair<string, object?>> Values);

/// <summary>
/// Turns a routine name and the C# arguments into the text PostgreSQL runs. It is used only by DbExecutor, which is
/// the one place that talks to the database.
///
/// The C# object lists the arguments by name, for example new { tenantId, from = start }. Each name is matched to the
/// routine's own argument by dropping "p_" and the underscores and ignoring case, so tenantId matches p_tenant_id and
/// "from" matches p_from. A name that matches nothing, two names that match the same argument and a missing argument
/// without a default are all errors that name the routine and its arguments.
///
/// The text uses named notation, so the order in the C# object does not matter, and a cast to the type the
/// database declares, so the value is read as that type whatever type Npgsql chose for the .NET value:
///   select * from fn_audit_list(p_tenant_id => cast(@tenantId as uuid), p_from => cast(@from as timestamp with time zone))
///   call sp_auth_record_login(p_user_id => cast(@userId as uuid))
/// </summary>
internal static partial class RoutineCallBuilder
{
    private const string PlatformIdKey = "tenantid";

    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> PropertiesByType = new();

    // The names and types come from the database and from constants in the code. They are still checked, because they are
    // pasted into the statement text.
    [GeneratedRegex("^(fn|sp)_[a-z0-9_]+$")]
    private static partial Regex RoutineNamePattern();

    [GeneratedRegex("^p_[a-z0-9_]+$")]
    private static partial Regex ArgumentNamePattern();

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_ ]*(\.[A-Za-z_][A-Za-z0-9_ ]*)?(\[\])*$")]
    private static partial Regex TypeNamePattern();

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex ParameterNamePattern();

    public static RoutineCall Build(RoutineSignature routine, object? arguments)
    {
        if (!RoutineNamePattern().IsMatch(routine.Name))
        {
            throw new ArgumentException($"'{routine.Name}' is not a routine name. A routine name starts with fn_ or sp_.", nameof(routine));
        }

        var given = Read(arguments);
        var byKey = new Dictionary<string, KeyValuePair<string, object?>>(StringComparer.Ordinal);
        foreach (var argument in given)
        {
            if (!ParameterNamePattern().IsMatch(argument.Key))
            {
                throw new ArgumentException($"{routine.Name}: '{argument.Key}' is not a usable argument name.");
            }

            if (!byKey.TryAdd(Normalize(argument.Key), argument))
            {
                throw new ArgumentException(
                    $"{routine.Name}: two C# arguments match the same database argument ('{byKey[Normalize(argument.Key)].Key}' and '{argument.Key}'). Arguments are {routine.Describe()}.");
            }
        }

        // The database has no institutes any more, but the services still hand the platform's id down as tenantId. Only that
        // one name may be left over; any other unknown name is still an error.
        if (!routine.ArgNames.Any(name => Normalize(name) == PlatformIdKey))
        {
            byKey.Remove(PlatformIdKey);
        }

        var parts = new List<string>(routine.ArgNames.Count);
        var values = new List<KeyValuePair<string, object?>>(routine.ArgNames.Count);
        List<string>? missing = null;
        var matched = 0;

        for (var i = 0; i < routine.ArgNames.Count; i++)
        {
            var name = routine.ArgNames[i];
            var type = routine.ArgTypes[i];
            if (!ArgumentNamePattern().IsMatch(name) || !TypeNamePattern().IsMatch(type))
            {
                throw new InvalidOperationException($"{routine.Name}: argument {i + 1} is declared as '{name} {type}', which the API cannot call.");
            }

            if (byKey.TryGetValue(Normalize(name), out var found))
            {
                parts.Add($"{name} => cast(@{found.Key} as {type})");
                values.Add(found);
                matched++;
            }
            else if (!routine.HasDefault(i))
            {
                (missing ??= []).Add(name);
            }
        }

        if (missing is not null)
        {
            throw new ArgumentException($"{routine.Name}: no value was given for {string.Join(", ", missing)}. Arguments are {routine.Describe()}.");
        }

        if (matched != byKey.Count)
        {
            var known = routine.ArgNames.Select(Normalize).ToHashSet(StringComparer.Ordinal);
            var unknown = byKey.Where(pair => !known.Contains(pair.Key)).Select(pair => pair.Value.Key);
            throw new ArgumentException($"{routine.Name}: the database has no argument for {string.Join(", ", unknown)}. Arguments are {routine.Describe()}.");
        }

        var sql = new StringBuilder(routine.IsProcedure ? "call " : "select * from ")
            .Append(routine.Name)
            .Append('(')
            .AppendJoin(", ", parts)
            .Append(')')
            .ToString();

        return new RoutineCall(sql, values);
    }

    /// <summary>tenantId, TenantId, tenant_id and p_tenant_id all become "tenantid".</summary>
    internal static string Normalize(string name)
    {
        var start = name.StartsWith("p_", StringComparison.OrdinalIgnoreCase) ? 2 : 0;
        var builder = new StringBuilder(name.Length - start);
        for (var i = start; i < name.Length; i++)
        {
            if (name[i] != '_')
            {
                builder.Append(char.ToLowerInvariant(name[i]));
            }
        }

        return builder.ToString();
    }

    private static List<KeyValuePair<string, object?>> Read(object? arguments)
    {
        var list = new List<KeyValuePair<string, object?>>();
        if (arguments is null)
        {
            return list;
        }

        var properties = PropertiesByType.GetOrAdd(
            arguments.GetType(),
            type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.GetIndexParameters().Length == 0 && property.CanRead).ToArray());

        foreach (var property in properties)
        {
            list.Add(new KeyValuePair<string, object?>(property.Name, property.GetValue(arguments)));
        }

        return list;
    }
}

namespace Pariksha.Infrastructure.Persistence;

/// <summary>
/// What PostgreSQL says about one routine: its kind and the name and type of every argument.
/// The list comes from the database function fn_db_routines(), so the C# code never writes a cast.
/// </summary>
/// <param name="Name">For example fn_audit_list.</param>
/// <param name="IsProcedure">True for "create procedure" (called with CALL), false for "create function".</param>
/// <param name="ReturnsSet">True when a function returns rows.</param>
/// <param name="ArgNames">Argument names in order, for example p_tenant_id.</param>
/// <param name="ArgTypes">Argument types in the same order, for example uuid or "timestamp with time zone".</param>
/// <param name="FirstDefaultArg">1-based position of the first argument that has a default value, 0 when none has.</param>
internal sealed record RoutineSignature(
    string Name,
    bool IsProcedure,
    bool ReturnsSet,
    IReadOnlyList<string> ArgNames,
    IReadOnlyList<string> ArgTypes,
    int FirstDefaultArg)
{
    /// <summary>True when the argument at this 0-based index may be left out of a call.</summary>
    public bool HasDefault(int index) => FirstDefaultArg > 0 && index + 1 >= FirstDefaultArg;

    public string Describe() => $"{Name}({string.Join(", ", ArgNames)})";
}

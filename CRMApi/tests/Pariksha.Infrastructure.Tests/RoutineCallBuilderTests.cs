using Pariksha.Infrastructure.Persistence;

namespace Pariksha.Infrastructure.Tests;

public sealed class RoutineCallBuilderTests
{
    private static readonly RoutineSignature AuditList = new(
        "fn_audit_list",
        IsProcedure: false,
        ReturnsSet: true,
        ["p_tenant_id", "p_actor_id", "p_from", "p_to", "p_offset", "p_limit"],
        ["uuid", "uuid", "timestamp with time zone", "timestamp with time zone", "integer", "integer"],
        FirstDefaultArg: 0);

    private static readonly RoutineSignature RecordLogin = new(
        "sp_auth_record_login",
        IsProcedure: true,
        ReturnsSet: false,
        ["p_user_id", "p_google_subject", "p_avatar_url"],
        ["uuid", "text", "text"],
        FirstDefaultArg: 0);

    private static readonly RoutineSignature ExpireSubscriptions = new("sp_subscriptions_expire", true, false, [], [], 0);

    // The last argument has a default, like p_family of fn_question_update.
    private static readonly RoutineSignature WithDefault = new(
        "fn_question_update",
        false,
        false,
        ["p_tenant_id", "p_id", "p_family"],
        ["uuid", "uuid", "text"],
        FirstDefaultArg: 3);

    [Fact]
    public void A_function_is_called_with_named_arguments_and_the_types_the_database_declares()
    {
        var tenantId = Guid.NewGuid();
        var start = DateTimeOffset.UtcNow;

        var call = RoutineCallBuilder.Build(AuditList, new { tenantId, actorId = (Guid?)null, @from = start, to = start.AddDays(1), offset = 0, limit = 20 });

        Assert.Equal(
            "select * from fn_audit_list(p_tenant_id => cast(@tenantId as uuid), p_actor_id => cast(@actorId as uuid), "
            + "p_from => cast(@from as timestamp with time zone), p_to => cast(@to as timestamp with time zone), "
            + "p_offset => cast(@offset as integer), p_limit => cast(@limit as integer))",
            call.Sql);
        Assert.Equal(new[] { "tenantId", "actorId", "from", "to", "offset", "limit" }, call.Values.Select(value => value.Key));
        Assert.Equal(tenantId, call.Values[0].Value);
        Assert.Null(call.Values[1].Value);
    }

    [Fact]
    public void A_procedure_is_called_with_CALL()
    {
        var userId = Guid.NewGuid();

        var call = RoutineCallBuilder.Build(RecordLogin, new { userId, googleSubject = "sub-1", avatarUrl = (string?)null });

        Assert.Equal(
            "call sp_auth_record_login(p_user_id => cast(@userId as uuid), p_google_subject => cast(@googleSubject as text), p_avatar_url => cast(@avatarUrl as text))",
            call.Sql);
    }

    [Fact]
    public void The_order_in_the_C_sharp_object_does_not_matter()
    {
        var first = RoutineCallBuilder.Build(RecordLogin, new { userId = Guid.Empty, googleSubject = "a", avatarUrl = "b" });
        var second = RoutineCallBuilder.Build(RecordLogin, new { avatarUrl = "b", googleSubject = "a", userId = Guid.Empty });

        Assert.Equal(first.Sql, second.Sql);
    }

    [Fact]
    public void A_routine_without_arguments_takes_no_object()
    {
        Assert.Equal("call sp_subscriptions_expire()", RoutineCallBuilder.Build(ExpireSubscriptions, null).Sql);
        Assert.Empty(RoutineCallBuilder.Build(ExpireSubscriptions, null).Values);
    }

    [Theory]
    [InlineData("tenantId")]
    [InlineData("TenantId")]
    [InlineData("tenant_id")]
    [InlineData("p_tenant_id")]
    public void Names_are_matched_without_p_underscores_and_case(string name)
    {
        Assert.Equal("tenantid", RoutineCallBuilder.Normalize(name));
    }

    [Fact]
    public void A_default_argument_can_be_left_out_or_given()
    {
        var left = RoutineCallBuilder.Build(WithDefault, new { tenantId = Guid.Empty, id = Guid.Empty });
        var given = RoutineCallBuilder.Build(WithDefault, new { tenantId = Guid.Empty, id = Guid.Empty, family = "jee" });

        Assert.Equal("select * from fn_question_update(p_tenant_id => cast(@tenantId as uuid), p_id => cast(@id as uuid))", left.Sql);
        Assert.EndsWith("p_family => cast(@family as text))", given.Sql);
    }

    [Fact]
    public void A_missing_argument_without_a_default_is_an_error_that_names_it()
    {
        var error = Assert.Throws<ArgumentException>(() => RoutineCallBuilder.Build(RecordLogin, new { userId = Guid.Empty, googleSubject = "a" }));

        Assert.Contains("p_avatar_url", error.Message);
        Assert.Contains("sp_auth_record_login", error.Message);
    }

    [Fact]
    public void An_argument_the_database_does_not_have_is_an_error_that_names_it()
    {
        var error = Assert.Throws<ArgumentException>(
            () => RoutineCallBuilder.Build(RecordLogin, new { userId = Guid.Empty, googleSubject = "a", avatarUrl = "b", nickname = "c" }));

        Assert.Contains("nickname", error.Message);
        Assert.Contains("p_user_id", error.Message);
    }

    [Fact]
    public void Two_C_sharp_names_for_one_database_argument_are_an_error()
    {
        var error = Assert.Throws<ArgumentException>(
            () => RoutineCallBuilder.Build(RecordLogin, new { userId = Guid.Empty, user_id = Guid.Empty, googleSubject = "a", avatarUrl = "b" }));

        Assert.Contains("same database argument", error.Message);
    }

    [Fact]
    public void A_name_that_is_not_a_routine_is_refused()
    {
        var bad = new RoutineSignature("select 1; --", false, false, [], [], 0);

        Assert.Throws<ArgumentException>(() => RoutineCallBuilder.Build(bad, null));
    }

    [Fact]
    public void An_argument_type_with_odd_characters_is_refused()
    {
        var bad = new RoutineSignature("fn_x", false, false, ["p_a"], ["uuid); drop table users; --"], 0);

        Assert.Throws<InvalidOperationException>(() => RoutineCallBuilder.Build(bad, new { a = 1 }));
    }

    [Fact]
    public void Array_and_multi_word_types_are_allowed()
    {
        var routine = new RoutineSignature("fn_x", false, true, ["p_ids", "p_at"], ["uuid[]", "timestamp with time zone"], 0);

        var call = RoutineCallBuilder.Build(routine, new { ids = new[] { Guid.Empty }, at = DateTimeOffset.UtcNow });

        Assert.Equal("select * from fn_x(p_ids => cast(@ids as uuid[]), p_at => cast(@at as timestamp with time zone))", call.Sql);
    }

    [Fact]
    public void The_platform_id_is_left_out_when_the_routine_does_not_take_it()
    {
        var routine = new RoutineSignature("fn_batches_list", false, true, ["p_id"], ["uuid"], 0);

        var call = RoutineCallBuilder.Build(routine, new { tenantId = Guid.NewGuid(), id = Guid.Empty });

        Assert.Equal("select * from fn_batches_list(p_id => cast(@id as uuid))", call.Sql);
        Assert.Equal("id", Assert.Single(call.Values).Key);
        Assert.Throws<ArgumentException>(() => RoutineCallBuilder.Build(routine, new { tenantId = Guid.NewGuid(), id = Guid.Empty, other = 1 }));
    }
}

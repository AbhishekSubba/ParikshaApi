\set ON_ERROR_STOP on
\pset pager off
-- The routine catalog the API builds its calls from (fn_db_routines) and the function that marks a platform call
-- (fn_app_set_context). Runs as the application role, after the other tests, so it sees every routine.

\echo '=== 12.1 every routine can be called by name'
do $$
declare bad text;
begin
  assert (select count(*) from fn_db_routines()) > 200, 'the catalog lists the routines';

  -- the API finds a routine by its name alone, so a name has exactly one signature
  select string_agg(routine_name, ', ') into bad from (select routine_name from fn_db_routines() group by routine_name having count(*) > 1) x;
  assert bad is null, 'routines with two signatures: ' || coalesce(bad, '');

  -- every argument has a name, which the API matches to the C# argument of the same name
  select string_agg(routine_name, ', ') into bad from fn_db_routines() c where '' = any (c.arg_names) or cardinality(c.arg_names) <> cardinality(c.arg_types);
  assert bad is null, 'routines with an unnamed argument: ' || coalesce(bad, '');

  -- the names follow p_snake_case
  select string_agg(c.routine_name || '.' || n, ', ') into bad from fn_db_routines() c, unnest(c.arg_names) n where n !~ '^p_[a-z][a-z0-9_]*$';
  assert bad is null, 'argument names that are not p_snake_case: ' || coalesce(bad, '');

  -- the API matches "actorId" to p_actor_id by dropping "p_" and the underscores, so two arguments of one routine must not collapse to one name
  select string_agg(routine_name, ', ') into bad from (
    select c.routine_name from fn_db_routines() c, unnest(c.arg_names) n
    group by c.routine_name having count(*) <> count(distinct replace(substr(n, 3), '_', ''))) x;
  assert bad is null, 'routines with colliding argument names: ' || coalesce(bad, '');

  -- the two kinds
  assert (select count(*) from fn_db_routines() where routine_kind = 'procedure') = 9, 'nine procedures: ' || (select count(*) from fn_db_routines() where routine_kind = 'procedure');
  assert (select count(*) from fn_db_routines() where routine_kind not in ('function', 'procedure')) = 0;
end $$;

\echo '=== 12.2 what the catalog says about known routines'
do $$
declare r record;
begin
  select * into r from fn_db_routines() where routine_name = 'fn_audit_list';
  assert r.routine_kind = 'function' and r.returns_set, 'a list function returns rows';
  assert r.arg_names[1] = 'p_actor_id' and r.arg_types[1] = 'uuid', 'first argument: ' || r.arg_names[1] || ' ' || r.arg_types[1];
  assert 'p_from' = any (r.arg_names), 'the names are the ones in the routine';
  assert r.arg_types[array_position(r.arg_names, 'p_from')] = 'timestamp with time zone', 'a time stamp type: ' || r.arg_types[array_position(r.arg_names, 'p_from')];
  assert r.first_default_arg = 0, 'no defaults';

  select * into r from fn_db_routines() where routine_name = 'sp_auth_insert_refresh_token';
  assert r.routine_kind = 'procedure' and not r.returns_set;
  assert r.arg_types[array_position(r.arg_names, 'p_created_ip')] in ('text', 'inet'), 'the address type is declared: ' || r.arg_types[array_position(r.arg_names, 'p_created_ip')];

  select * into r from fn_db_routines() where routine_name = 'sp_subscriptions_expire';
  assert r.routine_kind = 'procedure' and cardinality(r.arg_names) = 0 and cardinality(r.arg_types) = 0 and r.first_default_arg = 0, 'a procedure with no arguments';

  select * into r from fn_db_routines() where routine_name = 'fn_question_update';
  assert r.arg_names[r.first_default_arg:] = array['p_family','p_alternate_answers','p_marks_to_all'], 'only the last three arguments have a default: ' || r.first_default_arg;

  assert exists (select 1 from fn_db_routines() where routine_name = 'fn_db_routines' and returns_set), 'the catalog lists itself';
  assert not exists (select 1 from fn_db_routines() where routine_name like 'app\_%' or routine_name like 'trg\_%'), 'helpers are not listed';
end $$;

\echo '=== 12.3 fn_app_set_context marks a platform call for the transaction'
do $$
begin
  perform fn_app_set_context('off');
  assert not app_is_platform(), 'not a platform call';
  perform fn_app_set_context('on');
  assert app_is_platform(), 'a platform call';
  perform fn_app_set_context('anything else');
  assert not app_is_platform(), 'other texts mean off';
  perform fn_app_set_context(null);
  assert not app_is_platform(), 'and so does null';
end $$;

\echo '=== 12.4 nothing of the institute model is left'
do $$
declare bad text;
begin
  select string_agg(table_name || '.' || column_name, ', ') into bad from information_schema.columns
  where table_schema = 'public' and (column_name ~ 'tenant' or table_name ~ 'tenant');
  assert bad is null, 'columns: ' || bad;
  select string_agg(p.proname, ', ') into bad from pg_proc p where p.pronamespace = 'public'::regnamespace and (p.proname ~ 'tenant' or p.prosrc ~ 'tenant');
  assert bad is null, 'routines: ' || bad;
  assert (select string_agg(tablename, ',') from pg_policies where schemaname = 'public' and tablename <> 'audit_logs') is null, 'policies';
  assert (select count(*) from pg_policies where schemaname = 'public') = 3, 'the audit log keeps its three';
end $$;

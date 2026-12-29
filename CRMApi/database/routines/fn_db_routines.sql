-- The list of routines the API can call, with the name and type of every argument. The API reads it once, when
-- it first calls the database, and builds each call from it: "select * from fn_x(p_id => cast(@id as uuid))" or
-- "call sp_x(p_id => cast(@id as uuid))". Because the casts come from here, the C# code never writes SQL or a cast.
--   routine_kind      function or procedure
--   returns_set       true when the function returns rows
--   arg_names         argument names in order, for example {p_tenant_id,p_from}
--   arg_types         argument types in the same order, for example {uuid,"timestamp with time zone"}
--   first_default_arg 1-based position of the first argument that has a default value, 0 when none has
select app_drop_routine('fn_db_routines');

create function fn_db_routines()
returns table (
    routine_name text,
    routine_kind text,
    returns_set boolean,
    arg_names text[],
    arg_types text[],
    first_default_arg integer
)
language sql
stable
as $$
    select p.proname::text,
           case p.prokind when 'p' then 'procedure' else 'function' end,
           p.proretset,
           coalesce((select array_agg(coalesce(p.proargnames[a.n], '') order by a.n)
                     from generate_series(1, p.pronargs::integer) as a(n)), '{}'::text[]),
           coalesce((select array_agg(format_type(p.proargtypes[a.n - 1], null) order by a.n)
                     from generate_series(1, p.pronargs::integer) as a(n)), '{}'::text[]),
           case when p.pronargdefaults = 0 then 0 else p.pronargs::integer - p.pronargdefaults::integer + 1 end
    from pg_proc p
    where p.pronamespace = 'public'::regnamespace
      and p.prokind in ('f', 'p')
      and (p.proname like 'fn\_%' or p.proname like 'sp\_%')
    order by p.proname
$$;

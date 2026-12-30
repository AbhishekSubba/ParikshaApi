-- The platform: the one row of tenants that everybody and everything belongs to. Returns no row on a database that was never started.
select app_drop_routine('fn_platform_get');

create function fn_platform_get()
returns setof tenants
language sql
stable
as $$
    select t.*
    from tenants t
    where t.deleted_at is null
    order by t.created_at, t.id
    limit 1
$$;

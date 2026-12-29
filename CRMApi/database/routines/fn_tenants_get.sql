-- One institute by id. Returns no row when it does not exist or was deleted.
select app_drop_routine('fn_tenants_get');

create function fn_tenants_get(p_id uuid)
returns setof tenants
language sql
stable
as $$
    select t.*
    from tenants t
    where t.id = p_id
      and t.deleted_at is null
$$;

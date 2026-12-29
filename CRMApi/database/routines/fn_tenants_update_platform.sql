-- The SuperAdmin changes plan, status and trial end. Returns no row when the institute does not exist.
select app_drop_routine('fn_tenants_update_platform');

create function fn_tenants_update_platform(p_id uuid, p_plan text, p_status text, p_trial_ends_at timestamptz)
returns setof tenants
language plpgsql
as $$
begin
    return query
    update tenants t
    set plan = p_plan,
        status = p_status,
        trial_ends_at = p_trial_ends_at
    where t.id = p_id
      and t.deleted_at is null
    returning t.*;
end;
$$;

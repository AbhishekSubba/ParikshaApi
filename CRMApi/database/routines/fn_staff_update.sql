-- Changes a staff member's role and area. Returns no row when the person is not staff of this institute.
-- Raises PK001 (last_admin) when the change would leave the institute without an InstituteAdmin.
select app_drop_routine('fn_staff_update');

create function fn_staff_update(p_tenant_id uuid, p_id uuid, p_role text, p_area text)
returns table (
    id uuid,
    full_name text,
    email text,
    role text,
    status text,
    area text,
    last_login_at timestamptz)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_current_role text;
begin
    if p_role not in ('InstituteAdmin', 'Teacher', 'Counsellor', 'Accounts') then
        raise exception 'invalid_staff_role' using errcode = 'PK003';
    end if;

    -- One admin change at a time per institute, so two people cannot demote each other together.
    perform pg_advisory_xact_lock(hashtextextended(p_tenant_id::text, 0));

    select u.role into v_current_role
    from users u
    where u.id = p_id
      and u.tenant_id = p_tenant_id
      and u.deleted_at is null
      and u.role in ('InstituteAdmin', 'Teacher', 'Counsellor', 'Accounts')
    for update;

    if not found then
        return;
    end if;

    if v_current_role = 'InstituteAdmin' and p_role <> 'InstituteAdmin'
       and not exists (select 1
                       from users x
                       where x.tenant_id = p_tenant_id
                         and x.id <> p_id
                         and x.role = 'InstituteAdmin'
                         and x.status <> 'disabled'
                         and x.deleted_at is null) then
        raise exception 'last_admin' using errcode = 'PK001';
    end if;

    update users u set role = p_role where u.id = p_id;

    insert into staff_profiles (user_id, tenant_id, area)
    values (p_id, p_tenant_id, p_area)
    on conflict (user_id) do update set area = excluded.area, deleted_at = null;

    return query select * from fn_staff_get(p_tenant_id, p_id);
end;
$$;

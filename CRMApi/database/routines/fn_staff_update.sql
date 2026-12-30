-- Changes a staff member's role and area. Returns no row when the person is not staff of this institute, or when p_by_super_admin is false and
-- the change would make, change or keep back an Admin whose role somebody else has just changed: the row is looked at under its lock.
select app_drop_routine('fn_staff_update');

create function fn_staff_update(p_tenant_id uuid, p_id uuid, p_role text, p_area text, p_by_super_admin boolean default true)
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
    v_now text;
begin
    if p_role not in ('Admin', 'Teacher', 'Counsellor', 'Accounts') then
        raise exception 'invalid_staff_role' using errcode = 'PK003';
    end if;

    select u.role into v_now
    from users u
    where u.id = p_id
      and u.tenant_id = p_tenant_id
      and u.deleted_at is null
      and u.role in ('Admin', 'Teacher', 'Counsellor', 'Accounts')
    for update;

    if not found then
        return;
    end if;

    if not p_by_super_admin and (v_now = 'Admin') <> (p_role = 'Admin') then
        return;
    end if;

    update users u set role = p_role where u.id = p_id;

    insert into staff_profiles (user_id, tenant_id, area)
    values (p_id, p_tenant_id, p_area)
    on conflict (user_id) do update set area = excluded.area, deleted_at = null;

    return query select * from fn_staff_get(p_tenant_id, p_id);
end;
$$;

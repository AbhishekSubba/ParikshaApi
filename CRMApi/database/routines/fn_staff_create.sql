-- Adds a staff member who can sign in with Google. A duplicate email raises unique_violation
-- (constraint ux_users_email_key). Returns the saved row.
select app_drop_routine('fn_staff_create');

create function fn_staff_create(
    p_tenant_id uuid,
    p_id uuid,
    p_email text,
    p_email_key text,
    p_full_name text,
    p_role text,
    p_area text)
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
begin
    if p_role not in ('InstituteAdmin', 'Teacher', 'Counsellor', 'Accounts') then
        raise exception 'invalid_staff_role' using errcode = 'PK003';
    end if;

    insert into users (id, tenant_id, email, email_key, full_name, role, status)
    values (p_id, p_tenant_id, p_email, p_email_key, p_full_name, p_role, 'invited');

    insert into staff_profiles (user_id, tenant_id, area)
    values (p_id, p_tenant_id, p_area);

    return query select * from fn_staff_get(p_tenant_id, p_id);
end;
$$;

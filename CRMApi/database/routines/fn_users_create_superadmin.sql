-- Creates a platform SuperAdmin who stands above every Admin. Platform call. Returns the id. An owner who signed in
-- before the setting was made is a Student already: that account becomes the SuperAdmin.
select app_drop_routine('fn_users_create_superadmin');

create function fn_users_create_superadmin(p_tenant_id uuid, p_id uuid, p_email text, p_email_key text, p_full_name text)
returns uuid
language plpgsql
as $$
declare
    v_id uuid;
begin
    update users
    set role = 'SuperAdmin', tenant_id = p_tenant_id
    where email_key = p_email_key and deleted_at is null and role in ('Student', 'Applicant')
    returning id into v_id;
    if v_id is not null then
        return v_id;
    end if;

    insert into users (id, tenant_id, email, email_key, full_name, role, status)
    values (p_id, p_tenant_id, p_email, p_email_key, p_full_name, 'SuperAdmin', 'invited');
    return p_id;
end;
$$;

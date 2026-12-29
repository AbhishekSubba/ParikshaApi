-- Creates a platform SuperAdmin (no institute). Platform call. Returns the new id.
select app_drop_routine('fn_users_create_superadmin');

create function fn_users_create_superadmin(p_id uuid, p_email text, p_email_key text, p_full_name text)
returns uuid
language plpgsql
as $$
begin
    insert into users (id, tenant_id, email, email_key, full_name, role, status)
    values (p_id, null, p_email, p_email_key, p_full_name, 'SuperAdmin', 'invited');
    return p_id;
end;
$$;

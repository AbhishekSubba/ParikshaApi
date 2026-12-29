-- Adds a student account that can sign in with Google. Used by Module 6 (add student to a batch)
-- and by the demo seed. A duplicate email raises unique_violation (constraint ux_users_email_key).
-- Returns the new id.
select app_drop_routine('fn_students_create');

create function fn_students_create(
    p_tenant_id uuid,
    p_id uuid,
    p_email text,
    p_email_key text,
    p_full_name text,
    p_phone text,
    p_city text)
returns uuid
language plpgsql
as $$
begin
    insert into users (id, tenant_id, email, email_key, full_name, phone, role, status)
    values (p_id, p_tenant_id, p_email, p_email_key, p_full_name, p_phone, 'Student', 'invited');

    insert into student_profiles (user_id, tenant_id, city)
    values (p_id, p_tenant_id, p_city);

    return p_id;
end;
$$;

-- Finds students of an institute by the normalised form of their email (users.email_key).
select app_drop_routine('fn_students_find_by_emails');

create function fn_students_find_by_emails(p_tenant_id uuid, p_email_keys text[])
returns table (id uuid, email_key text, full_name text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select u.id, u.email_key, u.full_name
    from users u
    where u.tenant_id = p_tenant_id
      and u.role = 'Student'
      and u.deleted_at is null
      and u.email_key = any (coalesce(p_email_keys, array[]::text[]));
end;
$$;

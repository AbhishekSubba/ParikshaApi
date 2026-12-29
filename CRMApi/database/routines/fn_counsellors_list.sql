-- The staff who can look after leads: counsellors and admins whose account is not disabled.
select app_drop_routine('fn_counsellors_list');

create function fn_counsellors_list(p_tenant_id uuid)
returns table (id uuid, full_name text)
language sql
stable
as $$
    select u.id, u.full_name
    from users u
    where u.tenant_id = p_tenant_id
      and u.deleted_at is null
      and u.status <> 'disabled'
      and u.role in ('Counsellor', 'InstituteAdmin')
    order by lower(u.full_name), u.id
$$;

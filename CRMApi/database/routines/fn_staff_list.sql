-- Everyone who works at the institute and can sign in. Students and the SuperAdmin are not staff.
select app_drop_routine('fn_staff_list');

create function fn_staff_list(p_tenant_id uuid)
returns table (
    id uuid,
    full_name text,
    email text,
    role text,
    status text,
    area text,
    last_login_at timestamptz)
language sql
stable
as $$
    select u.id, u.full_name, u.email, u.role, u.status, coalesce(sp.area, ''), u.last_login_at
    from users u
    left join staff_profiles sp on sp.user_id = u.id and sp.deleted_at is null
    where u.tenant_id = p_tenant_id
      and u.deleted_at is null
      and u.role in ('InstituteAdmin', 'Teacher', 'Counsellor', 'Accounts')
    order by lower(u.full_name), u.id
$$;

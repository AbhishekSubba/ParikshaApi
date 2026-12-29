-- The same shape as fn_auth_find_login_account, for one user by id. Used by /auth/me and token refresh.
select app_drop_routine('fn_auth_get_account');

create function fn_auth_get_account(p_user_id uuid)
returns table (
    id uuid,
    tenant_id uuid,
    email text,
    full_name text,
    phone text,
    avatar_url text,
    role text,
    status text,
    google_subject text,
    last_login_at timestamptz,
    preferred_language text,
    tenant_slug text,
    tenant_name text,
    tenant_status text,
    area text,
    city text)
language sql
stable
as $$
    select u.id, u.tenant_id, u.email, u.full_name, u.phone, u.avatar_url, u.role, u.status,
           u.google_subject, u.last_login_at, u.preferred_language,
           t.slug, t.name, t.status, sp.area, stp.city
    from users u
    left join tenants t on t.id = u.tenant_id and t.deleted_at is null
    left join staff_profiles sp on sp.user_id = u.id and sp.deleted_at is null
    left join student_profiles stp on stp.user_id = u.id and stp.deleted_at is null
    where u.id = p_user_id
      and u.deleted_at is null
$$;

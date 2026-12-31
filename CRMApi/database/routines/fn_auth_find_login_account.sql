-- Finds who is signing in. A match on the Google subject wins over a match on the email key,
-- so a user whose Gmail address changed still gets in. Platform call.
select app_drop_routine('fn_auth_find_login_account');

create function fn_auth_find_login_account(p_email_key text, p_google_subject text)
returns table (
    id uuid,
    platform_id uuid,
    email text,
    full_name text,
    phone text,
    avatar_url text,
    role text,
    status text,
    google_subject text,
    last_login_at timestamptz,
    preferred_language text,
    platform_slug text,
    platform_name text,
    area text,
    city text)
language sql
stable
as $$
    select u.id, g.id, u.email, u.full_name, u.phone, u.avatar_url, u.role, u.status,
           u.google_subject, u.last_login_at, u.preferred_language,
           g.slug, g.name, sp.area, stp.city
    from users u
    left join platform_profile g on true
    left join staff_profiles sp on sp.user_id = u.id and sp.deleted_at is null
    left join student_profiles stp on stp.user_id = u.id and stp.deleted_at is null
    where u.deleted_at is null
      and ((p_google_subject is not null and u.google_subject = p_google_subject)
           or u.email_key = p_email_key)
    order by (u.google_subject is not distinct from p_google_subject) desc
    limit 1
$$;

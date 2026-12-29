-- Called after a successful Google sign-in. Binds the Google subject the first time, moves an
-- invited user to active, and stamps the last login. A subject already used by another user raises
-- unique_violation (constraint ux_users_google_subject).
select app_drop_routine('sp_auth_record_login');

create procedure sp_auth_record_login(p_user_id uuid, p_google_subject text, p_avatar_url text)
language plpgsql
as $$
begin
    update users u
    set google_subject = coalesce(u.google_subject, p_google_subject),
        status = case when u.status = 'invited' then 'active' else u.status end,
        avatar_url = coalesce(p_avatar_url, u.avatar_url),
        last_login_at = now()
    where u.id = p_user_id
      and u.deleted_at is null;
end;
$$;

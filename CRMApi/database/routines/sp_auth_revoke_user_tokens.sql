-- Revokes every live refresh token of a user (account removed or disabled).
select app_drop_routine('sp_auth_revoke_user_tokens');

create procedure sp_auth_revoke_user_tokens(p_user_id uuid, p_reason text)
language plpgsql
as $$
begin
    update refresh_tokens rt
    set revoked_at = now(), revoked_reason = p_reason
    where rt.user_id = p_user_id
      and rt.revoked_at is null;
end;
$$;

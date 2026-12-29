-- Logout: revokes the whole family of the presented refresh token. Unknown tokens are ignored,
-- so logout is always safe to call.
select app_drop_routine('sp_auth_revoke_token_family');

create procedure sp_auth_revoke_token_family(p_token_hash bytea, p_reason text)
language plpgsql
as $$
begin
    update refresh_tokens rt
    set revoked_at = now(), revoked_reason = p_reason
    where rt.revoked_at is null
      and rt.family_id in (select x.family_id from refresh_tokens x where x.token_hash = p_token_hash);
end;
$$;

-- Stores a new refresh token (its hash) at sign-in. A sign-in starts a new family.
select app_drop_routine('sp_auth_insert_refresh_token');

create procedure sp_auth_insert_refresh_token(
    p_id uuid,
    p_user_id uuid,
    p_tenant_id uuid,
    p_token_hash bytea,
    p_family_id uuid,
    p_expires_at timestamptz,
    p_created_ip inet,
    p_user_agent text)
language plpgsql
as $$
begin
    insert into refresh_tokens (id, user_id, tenant_id, token_hash, family_id, expires_at, created_ip, user_agent)
    values (p_id, p_user_id, p_tenant_id, p_token_hash, p_family_id, p_expires_at, p_created_ip, left(p_user_agent, 300));
end;
$$;

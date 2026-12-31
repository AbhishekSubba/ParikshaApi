-- Swaps a refresh token for a new one in one atomic step.
--   outcome ok               the old token is marked used and the new one is stored (same family)
--   outcome not_found        no such token
--   outcome expired          the token is past its expiry
--   outcome revoked          the token was revoked by logout or because the account was removed
--   outcome recently_rotated the token was used a moment ago (two tabs refreshing together): refused, family kept
--   outcome reused           the token was used before and not just now: the whole family is revoked
-- Platform call. The row lock makes two parallel refreshes with the same token take turns.
select app_drop_routine('fn_auth_rotate_refresh_token');

create function fn_auth_rotate_refresh_token(
    p_old_hash bytea,
    p_new_id uuid,
    p_new_hash bytea,
    p_new_expires_at timestamptz,
    p_created_ip inet,
    p_user_agent text,
    p_reuse_grace_seconds int)
returns table (outcome text, user_id uuid, platform_id uuid, family_id uuid)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_old refresh_tokens%rowtype;
begin
    select rt.* into v_old
    from refresh_tokens rt
    where rt.token_hash = p_old_hash
    for update;

    if not found then
        return query select 'not_found'::text, null::uuid, null::uuid, null::uuid;
        return;
    end if;

    if v_old.revoked_at is not null then
        if v_old.revoked_reason = 'rotated' then
            if v_old.revoked_at > now() - make_interval(secs => p_reuse_grace_seconds) then
                return query select 'recently_rotated'::text, v_old.user_id, (select g.id from platform_profile g), v_old.family_id;
                return;
            end if;

            update refresh_tokens rt
            set revoked_at = now(), revoked_reason = 'reuse_detected'
            where rt.family_id = v_old.family_id and rt.revoked_at is null;

            return query select 'reused'::text, v_old.user_id, (select g.id from platform_profile g), v_old.family_id;
            return;
        end if;

        return query select 'revoked'::text, v_old.user_id, (select g.id from platform_profile g), v_old.family_id;
        return;
    end if;

    if v_old.expires_at <= now() then
        return query select 'expired'::text, v_old.user_id, (select g.id from platform_profile g), v_old.family_id;
        return;
    end if;

    insert into refresh_tokens (id, user_id, token_hash, family_id, expires_at, created_ip, user_agent)
    values (p_new_id, v_old.user_id, p_new_hash, v_old.family_id, p_new_expires_at,
            p_created_ip, left(p_user_agent, 300));

    update refresh_tokens rt
    set revoked_at = now(), revoked_reason = 'rotated', replaced_by_id = p_new_id
    where rt.id = v_old.id;

    return query select 'ok'::text, v_old.user_id, (select g.id from platform_profile g), v_old.family_id;
end;
$$;

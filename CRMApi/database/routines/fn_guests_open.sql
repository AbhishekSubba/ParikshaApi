-- Finds the visitor behind a browser's key, or makes a new one. p_key_hash is the hash of the key the browser sent (null when it has
-- none); p_new_key_hash is the hash of the key to give it when it is not known yet.
-- used is how many different papers this browser has started, paper_limit how many it may start.
select app_drop_routine('fn_guests_open');

create function fn_guests_open(
    p_tenant_id uuid,
    p_key_hash bytea,
    p_new_id uuid,
    p_new_key_hash bytea,
    p_ip inet,
    p_now timestamptz)
returns table (user_id uuid, is_new boolean, used integer, paper_limit integer)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_id uuid;
begin
    if p_key_hash is not null then
        update guests g set last_seen_at = p_now
        where g.key_hash = p_key_hash and g.tenant_id = p_tenant_id
        returning g.user_id into v_id;
    end if;

    if v_id is not null then
        return query
        select v_id, false,
               (select count(distinct a.test_id)::integer from attempts a where a.student_id = v_id and a.tenant_id = p_tenant_id),
               fn_guest_paper_limit();
        return;
    end if;

    -- The address ends in .invalid, which no mail system and no Google account can ever have.
    insert into users (id, tenant_id, email, email_key, full_name, role, status)
    values (p_new_id, p_tenant_id, 'guest-' || p_new_id || '@guest.invalid', 'guest-' || p_new_id || '@guest.invalid', 'Guest', 'Guest', 'active');

    insert into guests (user_id, tenant_id, key_hash, created_ip, last_seen_at)
    values (p_new_id, p_tenant_id, p_new_key_hash, p_ip, p_now);

    return query select p_new_id, true, 0, fn_guest_paper_limit();
end;
$$;

-- Marks a follow-up as done and writes it on the timeline. Doing it twice changes nothing. Returns false when it is not found.
select app_drop_routine('fn_follow_ups_done');

create function fn_follow_ups_done(p_tenant_id uuid, p_id uuid, p_actor_id uuid, p_actor_name text)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
declare
    v_lead uuid;
    v_kind text;
    v_done boolean;
begin
    select f.lead_id, f.kind, f.done into v_lead, v_kind, v_done
    from follow_ups f where f.id = p_id and f.tenant_id = p_tenant_id
    for update;

    if not found then
        return false;
    end if;
    if v_done then
        return true;
    end if;

    update follow_ups f set done = true, done_at = now() where f.id = p_id;

    insert into lead_events (tenant_id, lead_id, code, params, by_user_id, by_name)
    values (p_tenant_id, v_lead, 'follow-up-done', jsonb_build_object('kind', v_kind), p_actor_id, p_actor_name);

    return true;
end;
$$;

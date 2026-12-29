-- Moves a lead to another stage (not to "admitted": fn_leads_admit does that). Returns:
--   ok | not_found | already_admitted | use_admit
-- Moving a lead to the stage it is already in changes nothing and writes nothing.
select app_drop_routine('fn_leads_move');

create function fn_leads_move(
    p_tenant_id uuid,
    p_lead_id uuid,
    p_actor_id uuid,
    p_actor_name text,
    p_stage text,
    p_lost_reason text,
    p_lost_note text)
returns text
language plpgsql
as $$
#variable_conflict use_column
declare
    v_stage text;
begin
    select l.stage into v_stage
    from leads l where l.id = p_lead_id and l.tenant_id = p_tenant_id and l.deleted_at is null
    for update;

    if not found then
        return 'not_found';
    end if;
    if v_stage = p_stage then
        return 'ok';
    end if;
    if v_stage = 'admitted' then
        return 'already_admitted';
    end if;
    if p_stage = 'admitted' then
        return 'use_admit';
    end if;

    update leads l
    set stage = p_stage,
        lost_reason = case when p_stage = 'lost' then p_lost_reason end,
        lost_note = case when p_stage = 'lost' then nullif(btrim(p_lost_note), '') end
    where l.id = p_lead_id;

    insert into lead_events (tenant_id, lead_id, code, params, body, by_user_id, by_name)
    values (p_tenant_id, p_lead_id, 'stage-changed',
            jsonb_strip_nulls(jsonb_build_object('from', v_stage, 'to', p_stage,
                                                 'reason', case when p_stage = 'lost' then p_lost_reason end)),
            case when p_stage = 'lost' then nullif(btrim(p_lost_note), '') end,
            p_actor_id, p_actor_name);

    return 'ok';
end;
$$;

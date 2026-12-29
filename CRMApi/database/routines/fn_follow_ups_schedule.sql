-- Books a follow-up for a lead, for the lead's counsellor, and writes it on the timeline. Returns one row:
--   ok (id is set) | lead_not_found | lead_closed (the lead is admitted or lost)
select app_drop_routine('fn_follow_ups_schedule');

create function fn_follow_ups_schedule(
    p_tenant_id uuid,
    p_lead_id uuid,
    p_actor_id uuid,
    p_actor_name text,
    p_kind text,
    p_due_at timestamptz,
    p_note text)
returns table (code text, id uuid)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_stage text;
    v_counsellor uuid;
    v_id uuid := gen_random_uuid();
begin
    select l.stage, l.counsellor_id into v_stage, v_counsellor
    from leads l where l.id = p_lead_id and l.tenant_id = p_tenant_id and l.deleted_at is null;

    if not found then
        return query select 'lead_not_found'::text, null::uuid;
        return;
    end if;
    if v_stage not in ('new', 'contacted', 'demo-booked', 'negotiation') then
        return query select 'lead_closed'::text, null::uuid;
        return;
    end if;

    insert into follow_ups (id, tenant_id, lead_id, counsellor_id, kind, due_at, note, created_by)
    values (v_id, p_tenant_id, p_lead_id, v_counsellor, p_kind, p_due_at, coalesce(btrim(p_note), ''), p_actor_id);

    insert into lead_events (tenant_id, lead_id, code, params, body, by_user_id, by_name)
    values (p_tenant_id, p_lead_id, 'follow-up-scheduled',
            jsonb_build_object('kind', p_kind, 'at', to_char(p_due_at at time zone 'UTC', 'YYYY-MM-DD"T"HH24:MI:SS"Z"')),
            nullif(btrim(p_note), ''), p_actor_id, p_actor_name);

    return query select 'ok'::text, v_id;
end;
$$;

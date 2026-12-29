-- Writes one line on a lead's timeline and returns it. No row when the lead is not found.
select app_drop_routine('fn_leads_add_event');

create function fn_leads_add_event(
    p_tenant_id uuid,
    p_lead_id uuid,
    p_user_id uuid,
    p_user_name text,
    p_code text,
    p_params jsonb,
    p_body text)
returns table (id uuid, lead_id uuid, code text, params text, body text, at timestamptz, by_name text)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_id uuid := gen_random_uuid();
begin
    if not exists (select 1 from leads l where l.id = p_lead_id and l.tenant_id = p_tenant_id and l.deleted_at is null) then
        return;
    end if;

    insert into lead_events (id, tenant_id, lead_id, code, params, body, by_user_id, by_name)
    values (v_id, p_tenant_id, p_lead_id, p_code, coalesce(p_params, '{}'::jsonb), nullif(p_body, ''), p_user_id, p_user_name);

    return query
    select e.id, e.lead_id, e.code, e.params::text, e.body, e.at, e.by_name
    from lead_events e where e.id = v_id;
end;
$$;

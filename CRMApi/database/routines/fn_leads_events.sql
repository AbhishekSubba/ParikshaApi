-- The timeline of a lead, newest first (at most 300).
select app_drop_routine('fn_leads_events');

create function fn_leads_events(p_tenant_id uuid, p_lead_id uuid)
returns table (id uuid, lead_id uuid, code text, params text, body text, at timestamptz, by_name text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select e.id, e.lead_id, e.code, e.params::text, e.body, e.at, e.by_name
    from lead_events e
    where e.tenant_id = p_tenant_id and e.lead_id = p_lead_id
    order by e.at desc, e.id
    limit 300;
end;
$$;

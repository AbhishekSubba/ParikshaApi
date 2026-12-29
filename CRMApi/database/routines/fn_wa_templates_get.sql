-- One template, by id or by purpose ("fee-reminder"). Pass one of the two; no row when there is none.
select app_drop_routine('fn_wa_templates_get');

create function fn_wa_templates_get(p_tenant_id uuid, p_id uuid default null, p_purpose text default null)
returns table (
    id uuid,
    name text,
    body text,
    variables text[],
    status text,
    purpose text,
    suggested_audience text,
    used_count integer,
    submitted_on date,
    rejection_reason text,
    created_at timestamptz)
language plpgsql
as $$
#variable_conflict use_column
begin
    perform fn_wa_ensure_default_templates(p_tenant_id);

    return query
    select t.id, t.name, t.body, t.variables, t.status, t.purpose, t.suggested_audience, t.used_count,
           t.submitted_on, t.rejection_reason, t.created_at
    from whatsapp_templates t
    where t.tenant_id = p_tenant_id
      and t.deleted_at is null
      and ((p_id is not null and t.id = p_id)
           or (p_id is null and p_purpose is not null and t.purpose = p_purpose));
end;
$$;

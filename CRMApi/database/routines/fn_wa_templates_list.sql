-- Every template of the institute, newest activity first: approved ones that are used most come first so the picker
-- opens on the ones the staff reach for, then the ones waiting for WhatsApp.
select app_drop_routine('fn_wa_templates_list');

create function fn_wa_templates_list(p_tenant_id uuid)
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
    where t.tenant_id = p_tenant_id and t.deleted_at is null
    order by case t.status when 'approved' then 0 when 'in-review' then 1 else 2 end,
             t.used_count desc, lower(t.name), t.id;
end;
$$;

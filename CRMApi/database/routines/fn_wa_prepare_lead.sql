-- Gets one message to a lead ready: checks the lead agreed and the template is approved, and fills the template with the lead's details.
--   Student name  the lead's name
--   Batch name    the batch the family asked for, when they said one
--   Amount        what the lead would pay: the course fee less the scholarship
-- code: ok | LEAD_NOT_FOUND | TEMPLATE_NOT_FOUND | TEMPLATE_NOT_APPROVED | NO_CONSENT | DETAILS_MISSING (missing says which).
-- Nothing is written.
select app_drop_routine('fn_wa_prepare_lead');

create function fn_wa_prepare_lead(p_tenant_id uuid, p_lead_id uuid, p_template_id uuid)
returns table (
    code text,
    template_id uuid,
    template_name text,
    provider_template_id text,
    recipient_name text,
    to_phone text,
    body text,
    variables text,
    missing text[])
language plpgsql
as $$
#variable_conflict use_column
declare
    v_lead record;
    v_template record;
    v_values jsonb;
    v_missing text[];
begin
    perform fn_wa_ensure_default_templates(p_tenant_id);

    select l.name, l.phone, l.whatsapp_opt_in, l.preferred_batch, l.course_fee, l.scholarship_percent
    into v_lead
    from leads l
    where l.id = p_lead_id and l.tenant_id = p_tenant_id and l.deleted_at is null;

    if not found then
        return query select 'LEAD_NOT_FOUND'::text, null::uuid, null::text, null::text, null::text, null::text, null::text, null::text, null::text[];
        return;
    end if;

    select t.id, t.name, t.body, t.variables, t.status, t.provider_template_id into v_template
    from whatsapp_templates t
    where t.id = p_template_id and t.tenant_id = p_tenant_id and t.deleted_at is null;

    if not found then
        return query select 'TEMPLATE_NOT_FOUND'::text, null::uuid, null::text, null::text, v_lead.name, null::text, null::text, null::text, null::text[];
        return;
    end if;

    if v_template.status <> 'approved' then
        return query select 'TEMPLATE_NOT_APPROVED'::text, v_template.id, v_template.name, null::text, v_lead.name, null::text, null::text, null::text, null::text[];
        return;
    end if;

    if not v_lead.whatsapp_opt_in then
        return query select 'NO_CONSENT'::text, v_template.id, v_template.name, null::text, v_lead.name, null::text, null::text, null::text, null::text[];
        return;
    end if;

    v_values := jsonb_strip_nulls(jsonb_build_object(
        'Student name', v_lead.name,
        'Batch name', nullif(btrim(v_lead.preferred_batch), ''),
        'Amount', fn_wa_inr(round(v_lead.course_fee * (100 - v_lead.scholarship_percent) / 100, 0))));

    v_missing := coalesce(array(select v from unnest(v_template.variables) as v where not (v_values ? v)), '{}'::text[]);

    if cardinality(v_missing) > 0 then
        return query select 'DETAILS_MISSING'::text, v_template.id, v_template.name, null::text, v_lead.name, null::text, null::text, null::text, v_missing;
        return;
    end if;

    return query select 'ok'::text, v_template.id, v_template.name, v_template.provider_template_id, v_lead.name, v_lead.phone,
                        fn_wa_fill(v_template.body, v_values), v_values::text, '{}'::text[];
end;
$$;

-- Changes a template and sends it for approval again. code: ok | NOT_FOUND | IN_REVIEW | NAME_TAKEN.
-- A template that waits for WhatsApp cannot be changed. The one used for fee reminders stays "fee-reminder"; until the
-- change is approved fee reminders say that the template is not approved.
select app_drop_routine('fn_wa_templates_update');

create function fn_wa_templates_update(
    p_tenant_id uuid,
    p_id uuid,
    p_name text,
    p_body text,
    p_variables text[])
returns table (code text, id uuid)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_status text;
begin
    select t.status into v_status
    from whatsapp_templates t
    where t.id = p_id and t.tenant_id = p_tenant_id and t.deleted_at is null
    for update;

    if not found then
        return query select 'NOT_FOUND'::text, null::uuid;
        return;
    end if;

    if v_status = 'in-review' then
        return query select 'IN_REVIEW'::text, null::uuid;
        return;
    end if;

    if exists (select 1 from whatsapp_templates t
               where t.tenant_id = p_tenant_id and t.deleted_at is null and t.id <> p_id
                 and lower(t.name) = lower(btrim(p_name))) then
        return query select 'NAME_TAKEN'::text, null::uuid;
        return;
    end if;

    begin
        update whatsapp_templates t
        set name = btrim(p_name),
            body = btrim(p_body),
            variables = coalesce(p_variables, '{}'),
            status = 'in-review',
            rejection_reason = null,
            provider_template_id = null,
            reviewed_at = null,
            submitted_on = (now() at time zone 'Asia/Kolkata')::date,
            submitted_at = now()
        where t.id = p_id;
    exception when unique_violation then
        return query select 'NAME_TAKEN'::text, null::uuid;
        return;
    end;

    return query select 'ok'::text, p_id;
end;
$$;

-- Sends a saved draft now: it becomes "scheduled" for this moment and the next run of the worker picks it up.
-- code: ok | NOT_FOUND | NOT_DRAFT | TEMPLATE_NOT_APPROVED.
select app_drop_routine('fn_wa_campaigns_launch');

create function fn_wa_campaigns_launch(p_tenant_id uuid, p_id uuid)
returns table (code text)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_status text;
    v_template_status text;
begin
    select c.status, t.status into v_status, v_template_status
    from whatsapp_campaigns c
    join whatsapp_templates t on t.id = c.template_id
    where c.id = p_id and c.tenant_id = p_tenant_id and c.deleted_at is null
    for update of c;

    if not found or v_status = 'cancelled' then
        return query select 'NOT_FOUND'::text;
        return;
    end if;

    if v_status <> 'draft' then
        return query select 'NOT_DRAFT'::text;
        return;
    end if;

    if v_template_status <> 'approved' then
        return query select 'TEMPLATE_NOT_APPROVED'::text;
        return;
    end if;

    update whatsapp_campaigns c
    set status = 'scheduled', scheduled_at = now()
    where c.id = p_id;

    return query select 'ok'::text;
end;
$$;

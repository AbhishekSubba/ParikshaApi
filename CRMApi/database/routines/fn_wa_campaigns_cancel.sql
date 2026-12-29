-- Stops a campaign that has not finished. A draft or scheduled campaign is simply dropped. One that is sending keeps what was
-- already handed to WhatsApp; the messages still waiting are left unsent. code: ok | NOT_FOUND | ALREADY_SENT.
select app_drop_routine('fn_wa_campaigns_cancel');

create function fn_wa_campaigns_cancel(p_tenant_id uuid, p_id uuid)
returns table (code text, stopped integer)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_status text;
    v_stopped integer := 0;
begin
    select c.status into v_status
    from whatsapp_campaigns c
    where c.id = p_id and c.tenant_id = p_tenant_id and c.deleted_at is null
    for update;

    if not found or v_status = 'cancelled' then
        return query select 'NOT_FOUND'::text, 0;
        return;
    end if;

    if v_status = 'sent' then
        return query select 'ALREADY_SENT'::text, 0;
        return;
    end if;

    update whatsapp_messages m
    set status = 'skipped', error = 'The campaign was cancelled.', locked_at = null, locked_by = null
    where m.campaign_id = p_id and m.status = 'queued';
    get diagnostics v_stopped = row_count;

    update whatsapp_campaigns c
    set status = 'cancelled', completed_at = now()
    where c.id = p_id;

    return query select 'ok'::text, v_stopped;
end;
$$;

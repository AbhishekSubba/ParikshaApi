-- A report from WhatsApp about a message it took earlier. p_status: delivered | read | failed. Reports can arrive twice or out of
-- order, so a message only ever moves forward: sent -> delivered -> read. A "failed" report counts only for a message that
-- is still "sent" (WhatsApp took it but could not deliver it). code: ok | UNKNOWN_MESSAGE | IGNORED.
select app_drop_routine('fn_wa_status_apply');

create function fn_wa_status_apply(
    p_tenant_id uuid,
    p_provider_message_id text,
    p_status text,
    p_at timestamptz,
    p_error text)
returns text
language plpgsql
as $$
#variable_conflict use_column
declare
    v_id uuid;
    v_status text;
    v_at timestamptz := least(coalesce(p_at, now()), now());
begin
    select m.id, m.status into v_id, v_status
    from whatsapp_messages m
    where m.tenant_id = p_tenant_id and m.provider_message_id = p_provider_message_id
    for update;

    if not found then
        return 'UNKNOWN_MESSAGE';
    end if;

    if p_status = 'delivered' and v_status in ('sent', 'delivered', 'read') then
        update whatsapp_messages m
        set status = case when m.status = 'sent' then 'delivered' else m.status end,
            delivered_at = coalesce(m.delivered_at, v_at)
        where m.id = v_id;
        return 'ok';
    end if;

    if p_status = 'read' and v_status in ('sent', 'delivered', 'read') then
        update whatsapp_messages m
        set status = 'read',
            delivered_at = coalesce(m.delivered_at, v_at),
            read_at = coalesce(m.read_at, v_at)
        where m.id = v_id;
        return 'ok';
    end if;

    if p_status = 'failed' and v_status = 'sent' then
        update whatsapp_messages m
        set status = 'failed', error = left(coalesce(p_error, 'WhatsApp could not deliver the message.'), 500)
        where m.id = v_id;
        return 'ok';
    end if;

    return 'IGNORED';
end;
$$;

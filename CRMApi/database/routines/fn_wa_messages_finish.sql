-- Writes down what happened to a message the worker took. p_outcome:
--   delivered  WhatsApp took it and says it reached the phone
--   sent       WhatsApp took it
--   retry      it failed for now; p_retry_at is the next try
--   failed     it will never work (a wrong number, a refused template)
-- A campaign is finished when none of its messages waits any more. Returns false when the message was no longer being sent
-- (the campaign was cancelled, or the worker's lock had gone stale and someone else finished it).
select app_drop_routine('fn_wa_messages_finish');

create function fn_wa_messages_finish(
    p_id uuid,
    p_outcome text,
    p_provider_message_id text,
    p_error text,
    p_retry_at timestamptz)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
declare
    v_campaign_id uuid;
begin
    update whatsapp_messages m
    set status = case p_outcome
                     when 'delivered' then 'delivered'
                     when 'sent' then 'sent'
                     when 'retry' then 'queued'
                     else 'failed'
                 end,
        sent_at = case when p_outcome in ('sent', 'delivered') then now() else m.sent_at end,
        delivered_at = case when p_outcome = 'delivered' then now() else m.delivered_at end,
        provider_message_id = case when p_outcome in ('sent', 'delivered') then p_provider_message_id else m.provider_message_id end,
        next_attempt_at = case when p_outcome = 'retry' then coalesce(p_retry_at, now() + interval '5 minutes') else m.next_attempt_at end,
        error = case when p_outcome in ('sent', 'delivered') then null else left(p_error, 500) end,
        locked_at = null,
        locked_by = null
    where m.id = p_id and m.status = 'sending'
    returning m.campaign_id into v_campaign_id;

    if not found then
        return false;
    end if;

    if v_campaign_id is not null and not exists (
           select 1 from whatsapp_messages x where x.campaign_id = v_campaign_id and x.status in ('queued', 'sending')) then
        update whatsapp_campaigns c
        set status = 'sent', completed_at = now()
        where c.id = v_campaign_id and c.status = 'sending';
    end if;

    return true;
end;
$$;

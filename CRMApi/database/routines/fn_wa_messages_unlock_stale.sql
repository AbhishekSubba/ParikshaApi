-- A worker that stopped in the middle leaves messages "sending" for ever. After p_minutes they go back in the queue to be tried
-- again, unless they were tried p_max_attempts times already: then they are marked failed. This is why a message can, rarely,
-- be sent twice (the worker sent it and stopped before it wrote that down). Returns how many were put back or failed.
select app_drop_routine('fn_wa_messages_unlock_stale');

create function fn_wa_messages_unlock_stale(p_minutes integer, p_max_attempts integer)
returns integer
language plpgsql
as $$
#variable_conflict use_column
declare
    v_changed integer;
    v_campaigns uuid[];
begin
    with stale as (
        update whatsapp_messages m
        set status = case when m.attempts >= p_max_attempts then 'failed' else 'queued' end,
            error = case when m.attempts >= p_max_attempts then 'The worker stopped while sending this message.' else m.error end,
            next_attempt_at = now(),
            locked_at = null,
            locked_by = null
        where m.status = 'sending' and m.locked_at < now() - make_interval(mins => p_minutes)
        returning m.campaign_id, m.status
    )
    select count(*)::integer,
           array_agg(distinct s.campaign_id) filter (where s.campaign_id is not null and s.status = 'failed')
    into v_changed, v_campaigns
    from stale s;

    -- A campaign whose last waiting message just failed is finished.
    if v_campaigns is not null then
        update whatsapp_campaigns c
        set status = 'sent', completed_at = now()
        where c.id = any(v_campaigns)
          and c.status = 'sending'
          and not exists (select 1 from whatsapp_messages x where x.campaign_id = c.id and x.status in ('queued', 'sending'));
    end if;

    return v_changed;
end;
$$;

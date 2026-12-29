-- Starts a campaign whose time has come: works out who gets the message, fills in each person's details and queues one message
-- for each. Taking the campaign and queueing happen in one step, so two workers cannot both start it.
--   queued   messages waiting for the worker
--   skipped  people left out because the template needs a detail they do not have (their message row says which)
-- code: ok | NOT_DUE | TEMPLATE_IN_REVIEW (the template was changed after the campaign was made; it waits and is tried again)
--       | TEMPLATE_UNAVAILABLE (WhatsApp turned the changed template down; the campaign is dropped).
select app_drop_routine('fn_wa_campaigns_start');

create function fn_wa_campaigns_start(p_tenant_id uuid, p_id uuid, p_today date)
returns table (code text, queued integer, skipped integer)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_campaign whatsapp_campaigns%rowtype;
    v_template whatsapp_templates%rowtype;
    v_queued integer;
    v_skipped integer;
begin
    select c.* into v_campaign
    from whatsapp_campaigns c
    where c.id = p_id
      and c.tenant_id = p_tenant_id
      and c.deleted_at is null
      and c.status = 'scheduled'
      and c.scheduled_at <= now()
    for update skip locked;

    if not found then
        return query select 'NOT_DUE'::text, 0, 0;
        return;
    end if;

    select t.* into v_template from whatsapp_templates t where t.id = v_campaign.template_id;

    if v_template.status = 'in-review' then
        return query select 'TEMPLATE_IN_REVIEW'::text, 0, 0;
        return;
    end if;

    if v_template.status <> 'approved' or v_template.deleted_at is not null then
        update whatsapp_campaigns c
        set status = 'cancelled', completed_at = now()
        where c.id = v_campaign.id;
        return query select 'TEMPLATE_UNAVAILABLE'::text, 0, 0;
        return;
    end if;

    insert into whatsapp_messages
        (tenant_id, kind, campaign_id, template_id, student_id, to_phone, body, variables, status, error, created_by)
    select p_tenant_id,
           'campaign',
           v_campaign.id,
           v_template.id,
           m.student_id,
           m.phone,
           fn_wa_fill(v_template.body, x.vals),
           x.vals,
           case when cardinality(y.missing) > 0 then 'skipped' else 'queued' end,
           case when cardinality(y.missing) > 0 then 'Missing: ' || array_to_string(y.missing, ', ') end,
           v_campaign.created_by
    from fn_wa_audience_members(p_tenant_id, v_campaign.audience_key, p_today) m
    cross join lateral (select fn_wa_student_values(p_tenant_id, m.student_id) as vals) x
    cross join lateral (
        select coalesce(array(select v from unnest(v_template.variables) as v where not (x.vals ? v)), '{}'::text[]) as missing
    ) y
    where m.opted_in;

    select (count(*) filter (where s.status = 'queued'))::integer,
           (count(*) filter (where s.status = 'skipped'))::integer
    into v_queued, v_skipped
    from whatsapp_messages s
    where s.campaign_id = v_campaign.id;

    update whatsapp_campaigns c
    set status = case when v_queued = 0 then 'sent' else 'sending' end,
        started_at = now(),
        completed_at = case when v_queued = 0 then now() end,
        recipients = v_queued
    where c.id = v_campaign.id;

    update whatsapp_templates t
    set used_count = t.used_count + 1
    where t.id = v_template.id;

    return query select 'ok'::text, v_queued, v_skipped;
end;
$$;

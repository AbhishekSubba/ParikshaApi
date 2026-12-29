-- The campaigns of the institute, the latest first (at most 50), or one campaign when p_id is given. A cancelled campaign is not shown.
-- The numbers come from the messages: sent = handed to WhatsApp, delivered/read/replied = what WhatsApp or the family told us
-- (a read message was also delivered). failed = gave up after retrying, skipped = left out because a detail was missing.
select app_drop_routine('fn_wa_campaigns_list');

create function fn_wa_campaigns_list(p_tenant_id uuid, p_id uuid default null)
returns table (
    id uuid,
    name text,
    template_id uuid,
    template_name text,
    audience_key text,
    audience_name text,
    status text,
    scheduled_at timestamptz,
    recipients integer,
    sent integer,
    delivered integer,
    read integer,
    replied integer,
    failed integer,
    skipped integer)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select c.id, c.name, c.template_id, c.template_name, c.audience_key, c.audience_name, c.status, c.scheduled_at,
           c.recipients,
           coalesce(m.sent, 0), coalesce(m.delivered, 0), coalesce(m.read, 0), coalesce(m.replied, 0),
           coalesce(m.failed, 0), coalesce(m.skipped, 0)
    from whatsapp_campaigns c
    left join lateral (
        select (count(*) filter (where x.sent_at is not null))::integer as sent,
               (count(*) filter (where x.delivered_at is not null))::integer as delivered,
               (count(*) filter (where x.read_at is not null))::integer as read,
               (count(*) filter (where x.replied_at is not null))::integer as replied,
               (count(*) filter (where x.status = 'failed'))::integer as failed,
               (count(*) filter (where x.status = 'skipped'))::integer as skipped
        from whatsapp_messages x
        where x.campaign_id = c.id
    ) m on true
    where c.tenant_id = p_tenant_id
      and c.deleted_at is null
      and c.status <> 'cancelled'
      and (p_id is null or c.id = p_id)
    order by c.scheduled_at desc, c.id
    limit case when p_id is null then 50 else 1 end;
end;
$$;

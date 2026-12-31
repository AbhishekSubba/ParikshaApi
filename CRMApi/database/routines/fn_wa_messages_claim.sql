-- Takes up to p_limit queued messages whose time has come, for every institute, and marks them as being sent by p_worker.
-- "for update skip locked" means two workers never take the same row. attempts counts this try.
select app_drop_routine('fn_wa_messages_claim');

create function fn_wa_messages_claim(p_limit integer, p_worker text)
returns table (
    id uuid,
    platform_id uuid,
    template_id uuid,
    template_name text,
    provider_template_id text,
    to_phone text,
    body text,
    variables text,
    attempts integer)
language sql
as $$
    with picked as (
        select m.id
        from whatsapp_messages m
        where m.status = 'queued' and m.next_attempt_at <= now()
        order by m.next_attempt_at, m.id
        limit greatest(p_limit, 1)
        for update skip locked
    ),
    taken as (
        update whatsapp_messages m
        set status = 'sending', locked_at = now(), locked_by = p_worker, attempts = m.attempts + 1
        from picked
        where m.id = picked.id
        returning m.id, m.template_id, m.to_phone, m.body, m.variables, m.attempts
    )
    select k.id, (select g.id from platform_profile g), k.template_id, t.name, t.provider_template_id, k.to_phone, k.body, k.variables::text, k.attempts::integer
    from taken k
    join whatsapp_templates t on t.id = k.template_id
    order by k.id
$$;

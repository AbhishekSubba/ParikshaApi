-- The campaigns whose time has come, for every institute, oldest first. Run by the worker as the platform.
select app_drop_routine('fn_wa_campaigns_due');

create function fn_wa_campaigns_due(p_limit integer)
returns table (platform_id uuid, id uuid)
language sql
stable
as $$
    select (select g.id from platform_profile g), c.id
    from whatsapp_campaigns c
    where c.status = 'scheduled' and c.deleted_at is null and c.scheduled_at <= now()
    order by c.scheduled_at, c.id
    limit greatest(p_limit, 1)
$$;

-- The templates that wait for WhatsApp's answer, for every institute, the oldest first. Run by the review job as the platform.
select app_drop_routine('fn_wa_templates_pending');

create function fn_wa_templates_pending(p_limit integer)
returns table (
    platform_id uuid,
    id uuid,
    name text,
    body text,
    provider_template_id text,
    submitted_at timestamptz)
language sql
stable
as $$
    select (select g.id from platform_profile g), t.id, t.name, t.body, t.provider_template_id, t.submitted_at
    from whatsapp_templates t
    where t.status = 'in-review' and t.deleted_at is null
    order by t.submitted_at, t.id
    limit greatest(p_limit, 1)
$$;

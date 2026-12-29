-- Saves a campaign. p_when: now (goes out in the next minute), later (at p_scheduled_at), draft (kept, not sent).
-- code: ok | TEMPLATE_NOT_FOUND | TEMPLATE_NOT_APPROVED | AUDIENCE_NOT_FOUND | NOBODY_OPTED_IN. recipients is the number of people
-- the group holds now; the real number is fixed when the campaign starts.
select app_drop_routine('fn_wa_campaigns_create');

create function fn_wa_campaigns_create(
    p_tenant_id uuid,
    p_user_id uuid,
    p_name text,
    p_template_id uuid,
    p_audience_key text,
    p_when text,
    p_scheduled_at timestamptz,
    p_today date)
returns table (code text, id uuid, recipients integer)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_template record;
    v_batch_id uuid;
    v_batch_name text;
    v_recipients integer;
    v_id uuid := gen_random_uuid();
begin
    perform fn_wa_ensure_default_templates(p_tenant_id);

    select t.id, t.name, t.status into v_template
    from whatsapp_templates t
    where t.id = p_template_id and t.tenant_id = p_tenant_id and t.deleted_at is null;

    if not found then
        return query select 'TEMPLATE_NOT_FOUND'::text, null::uuid, 0;
        return;
    end if;

    if v_template.status <> 'approved' then
        return query select 'TEMPLATE_NOT_APPROVED'::text, null::uuid, 0;
        return;
    end if;

    if p_audience_key ~ '^batch:[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$' then
        v_batch_id := substr(p_audience_key, 7)::uuid;
        select b.name into v_batch_name
        from batches b
        where b.id = v_batch_id and b.tenant_id = p_tenant_id and b.deleted_at is null;

        if not found then
            return query select 'AUDIENCE_NOT_FOUND'::text, null::uuid, 0;
            return;
        end if;
    elsif coalesce(p_audience_key, '') not in ('overdue-fees', 'all-students') then
        return query select 'AUDIENCE_NOT_FOUND'::text, null::uuid, 0;
        return;
    end if;

    select count(*)::integer into v_recipients
    from fn_wa_audience_members(p_tenant_id, p_audience_key, p_today) m
    where m.opted_in;

    if v_recipients = 0 then
        return query select 'NOBODY_OPTED_IN'::text, null::uuid, 0;
        return;
    end if;

    insert into whatsapp_campaigns
        (id, tenant_id, name, template_id, template_name, audience_key, audience_name, status, scheduled_at, recipients, created_by)
    values
        (v_id, p_tenant_id, btrim(p_name), v_template.id, v_template.name, p_audience_key, v_batch_name,
         case when p_when = 'draft' then 'draft' else 'scheduled' end,
         case p_when when 'later' then p_scheduled_at else now() end,
         v_recipients, p_user_id);

    return query select 'ok'::text, v_id, v_recipients;
end;
$$;

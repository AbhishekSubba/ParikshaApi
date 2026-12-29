-- The live leads of the institute that have one of these phone numbers. Used by the lead import to find repeats.
select app_drop_routine('fn_leads_find_by_phones');

create function fn_leads_find_by_phones(p_tenant_id uuid, p_phones text[])
returns table (phone text, name text)
language sql
stable
as $$
    select l.phone, l.name
    from leads l
    where l.tenant_id = p_tenant_id and l.deleted_at is null
      and l.phone = any (coalesce(p_phones, array[]::text[]))
$$;

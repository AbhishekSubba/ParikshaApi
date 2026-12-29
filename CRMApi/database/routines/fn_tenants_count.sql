-- How many institutes match the same filters as fn_tenants_list.
select app_drop_routine('fn_tenants_count');

create function fn_tenants_count(p_search text, p_status text)
returns bigint
language sql
stable
as $$
    select count(*)
    from tenants t
    where t.deleted_at is null
      and (p_status is null or t.status = p_status)
      and (p_search is null
           or t.name ilike '%' || p_search || '%'
           or t.slug ilike '%' || p_search || '%'
           or t.contact_email ilike '%' || p_search || '%')
$$;

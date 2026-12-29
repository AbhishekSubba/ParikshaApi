-- Institutes for the SuperAdmin list, newest first. p_search matches name, slug and contact email.
select app_drop_routine('fn_tenants_list');

create function fn_tenants_list(p_search text, p_status text, p_limit int, p_offset int)
returns setof tenants
language sql
stable
as $$
    select t.*
    from tenants t
    where t.deleted_at is null
      and (p_status is null or t.status = p_status)
      and (p_search is null
           or t.name ilike '%' || p_search || '%'
           or t.slug ilike '%' || p_search || '%'
           or t.contact_email ilike '%' || p_search || '%')
    order by t.created_at desc, t.id desc
    limit greatest(p_limit, 1)
    offset greatest(p_offset, 0)
$$;

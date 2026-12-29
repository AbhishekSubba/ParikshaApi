-- One institute by its slug (the X-Tenant header). Slugs are stored lower case.
select app_drop_routine('fn_tenants_get_by_slug');

create function fn_tenants_get_by_slug(p_slug text)
returns setof tenants
language sql
stable
as $$
    select t.*
    from tenants t
    where t.slug = lower(p_slug)
      and t.deleted_at is null
$$;

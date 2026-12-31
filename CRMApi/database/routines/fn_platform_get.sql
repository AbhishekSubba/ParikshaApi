-- The platform's own name, address, tax and contact details: the one row of platform_profile. No row on a database that was never started.
select app_drop_routine('fn_platform_get');

create function fn_platform_get()
returns setof platform_profile
language sql
stable
as $$
    select g.* from platform_profile g
$$;

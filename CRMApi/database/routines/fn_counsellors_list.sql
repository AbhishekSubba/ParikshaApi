-- The staff who can look after leads: counsellors and admins whose account is not disabled.
select app_drop_routine('fn_counsellors_list');

create function fn_counsellors_list()
returns table (id uuid, full_name text)
language sql
stable
as $$
    select u.id, u.full_name
    from users u
    where u.deleted_at is null
      and u.status <> 'disabled'
      and u.role in ('Counsellor', 'Admin')
    order by lower(u.full_name), u.id
$$;

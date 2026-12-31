-- How many students the institute has, and how many signed in during the last seven days.
select app_drop_routine('fn_students_totals');

create function fn_students_totals()
returns table (students integer, active_last_7_days integer)
language sql
stable
as $$
    select count(*)::integer,
           (count(*) filter (where u.last_login_at >= now() - interval '7 days'))::integer
    from users u
    where u.role = 'Student' and u.deleted_at is null
$$;

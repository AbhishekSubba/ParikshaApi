-- Every city the institute's students live in, once, as they were first typed. For the city filter.
select app_drop_routine('fn_students_cities');

create function fn_students_cities()
returns table (city text)
language sql
stable
as $$
    select min(btrim(sp.city))
    from student_profiles sp
    join users u on u.id = sp.user_id and u.deleted_at is null and u.role = 'Student'
    where sp.deleted_at is null and btrim(coalesce(sp.city, '')) <> ''
    group by lower(btrim(sp.city))
    order by lower(btrim(min(sp.city)))
$$;

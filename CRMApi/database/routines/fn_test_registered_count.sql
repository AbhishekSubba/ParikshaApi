-- Visitors who are not signed in do not count. How many students have sat, or are sitting, a test. A student who sits it twice counts once.
select app_drop_routine('fn_test_registered_count');

create function fn_test_registered_count(p_test_id uuid)
returns integer
language plpgsql
stable
as $$
begin
    return (select count(distinct a.student_id)::integer
            from attempts a
            join users u on u.id = a.student_id and u.role <> 'Guest'
            where a.test_id = p_test_id);
end;
$$;

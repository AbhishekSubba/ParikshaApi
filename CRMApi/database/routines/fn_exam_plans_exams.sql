-- The exams a plan can hold, each with its number of free tests.
select app_drop_routine('fn_exam_plans_exams');

create function fn_exam_plans_exams()
returns table (code text, name text, free_test_count integer)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select e.code, e.short_name, e.free_test_count::integer
    from exams e
    order by e.display_order;
end;
$$;

-- The sections of a test, in order.
select app_drop_routine('fn_tests_sections');

create function fn_tests_sections(p_tenant_id uuid, p_test_id uuid)
returns table (
    id uuid,
    name text,
    subject_name text,
    display_order integer,
    question_count integer,
    duration_minutes integer,
    max_attempt_questions integer)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select s.id, s.name, s.subject_name, s.display_order::integer, s.question_count::integer,
           s.duration_minutes::integer, s.max_attempt_questions::integer
    from test_sections s
    where s.tenant_id = p_tenant_id
      and s.test_id = p_test_id
    order by s.display_order;
end;
$$;

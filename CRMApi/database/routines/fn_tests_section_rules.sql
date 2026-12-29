-- The marking rules of every section of a test.
select app_drop_routine('fn_tests_section_rules');

create function fn_tests_section_rules(p_tenant_id uuid, p_test_id uuid)
returns table (
    section_id uuid,
    question_type text,
    marks_correct numeric,
    marks_negative numeric,
    unattempted_marks numeric,
    partial_marking boolean,
    partial_marks_per_option numeric)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select r.section_id, r.question_type, r.marks_correct, r.marks_negative, r.unattempted_marks,
           r.partial_marking, r.partial_marks_per_option
    from test_section_rules r
    join test_sections s on s.id = r.section_id
    where r.tenant_id = p_tenant_id
      and s.test_id = p_test_id
    order by s.display_order, r.question_type;
end;
$$;

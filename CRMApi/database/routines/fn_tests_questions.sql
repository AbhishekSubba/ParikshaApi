-- The questions of a test with what the bank list shows for each, in section and display order.
-- Marks are the question's own default marks: the marking rules of the test are in fn_tests_section_rules.
select app_drop_routine('fn_tests_questions');

create function fn_tests_questions(p_tenant_id uuid, p_test_id uuid)
returns table (
    section_id uuid,
    display_order integer,
    id uuid,
    question_no bigint,
    stem_preview text,
    family text,
    subject_name text,
    topic_name text,
    type text,
    difficulty text,
    marks_correct numeric,
    marks_lost numeric,
    used_in_tests integer,
    updated_on date,
    status text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select tq.section_id,
           tq.display_order::integer,
           q.id,
           q.question_no,
           case when length(q.stem_text) > 150 then left(q.stem_text, 147) || '…' else q.stem_text end,
           q.family,
           sb.name,
           tp.name,
           q.type,
           q.difficulty,
           q.default_marks,
           q.default_negative,
           fn_question_used_in_tests(q.id),
           (q.updated_at at time zone 'Asia/Kolkata')::date,
           q.status
    from test_questions tq
    join test_sections ts on ts.id = tq.section_id
    join questions q on q.id = tq.question_id
    join subjects sb on sb.id = q.subject_id
    join topics tp on tp.id = q.topic_id
    where tq.tenant_id = p_tenant_id
      and tq.test_id = p_test_id
    order by ts.display_order, tq.display_order, q.id;
end;
$$;

-- The marks each question of a test carries, resolved the way the exam applies them: the override on the
-- test question, else the rule of its section for that question type, else the defaults of the question.
-- marks_negative is the marks LOST for a wrong answer, written as a positive number.
-- partial_per_option is set only when the section rule turns partial marking on.
-- The brief reads this to describe the marking, the paper reads it to print it beside each question,
-- and Module 5 reads it to mark the answers.
select app_drop_routine('fn_attempts_marking');

create function fn_attempts_marking(p_tenant_id uuid, p_test_id uuid)
returns table (
    section_id uuid,
    section_order integer,
    display_order integer,
    question_id uuid,
    type text,
    marks_correct numeric,
    marks_negative numeric,
    partial_per_option numeric)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select tq.section_id,
           ts.display_order::integer,
           tq.display_order::integer,
           tq.question_id,
           q.type,
           coalesce(tq.marks_correct, r.marks_correct, q.default_marks),
           coalesce(tq.marks_negative, r.marks_negative, q.default_negative),
           case when coalesce(r.partial_marking, false) then r.partial_marks_per_option end
    from test_questions tq
    join test_sections ts on ts.id = tq.section_id
    join questions q on q.id = tq.question_id
    left join test_section_rules r on r.section_id = tq.section_id and r.question_type = q.type
    where tq.tenant_id = p_tenant_id
      and tq.test_id = p_test_id
    order by ts.display_order, tq.display_order, tq.question_id;
end;
$$;

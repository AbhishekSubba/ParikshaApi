-- The answer key and the marking of every question of a test, in the order the author set. This is what scoring
-- reads. It carries the key, so only the server may call it, and nothing it returns goes to a student before the
-- result is released.
--
-- options is [{"key":"A","correct":true}] in the author's order, the same order fn_attempts_paper uses, so the
-- position of an option here is the position PaperShuffle shuffles.
-- marks_negative is the marks LOST for a wrong answer, a positive number.
-- max_attempt_questions is the limit of "answer any N" for the section, or null.
select app_drop_routine('fn_results_key');

create function fn_results_key(p_tenant_id uuid, p_test_id uuid)
returns table (
    section_id uuid,
    section_order integer,
    section_name text,
    max_attempt_questions integer,
    display_order integer,
    question_id uuid,
    type text,
    marks_correct numeric,
    marks_negative numeric,
    marks_unattempted numeric,
    partial_per_option numeric,
    numeric_answer double precision,
    numeric_tolerance double precision,
    subject text,
    topic text,
    difficulty text,
    passage_id uuid,
    options jsonb,
    alternate_answers jsonb,
    marks_to_all boolean)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select m.section_id,
           m.section_order,
           ts.name,
           ts.max_attempt_questions::integer,
           m.display_order,
           m.question_id,
           m.type,
           m.marks_correct,
           m.marks_negative,
           coalesce(r.unattempted_marks, 0),
           m.partial_per_option,
           q.numeric_answer,
           q.numeric_tolerance,
           su.name,
           tp.name,
           q.difficulty,
           q.passage_id,
           coalesce((select jsonb_agg(jsonb_build_object('key', o.option_key, 'correct', o.is_correct)
                                      order by o.display_order, o.option_key)
                     from question_options o
                     where o.question_id = q.id), '[]'::jsonb),
           q.alternate_answers,
           q.marks_to_all
    from fn_attempts_marking(p_tenant_id, p_test_id) m
    join questions q on q.id = m.question_id
    join test_sections ts on ts.id = m.section_id
    join subjects su on su.id = q.subject_id
    join topics tp on tp.id = q.topic_id
    left join test_section_rules r on r.section_id = m.section_id and r.question_type = q.type
    order by m.section_order, m.display_order, m.question_id;
end;
$$;

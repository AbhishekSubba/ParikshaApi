-- What the review screen shows for every question of a test: the text, the options with the key, and the
-- solution. The service calls this only when the result is released to the student. Options come back as
-- [{"key":"A","html":"...","correct":true}] in the author's order.
select app_drop_routine('fn_results_review');

create function fn_results_review(p_tenant_id uuid, p_test_id uuid)
returns table (
    section_id uuid,
    section_order integer,
    display_order integer,
    question_id uuid,
    type text,
    difficulty text,
    subject text,
    topic text,
    stem_html text,
    solution_html text,
    passage_id uuid,
    passage_title text,
    passage_html text,
    figure_url text,
    figure_alt text,
    figure_caption text,
    numeric_answer double precision,
    numeric_tolerance double precision,
    marks_correct numeric,
    marks_negative numeric,
    partial_per_option numeric,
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
           m.display_order,
           m.question_id,
           m.type,
           q.difficulty,
           su.name,
           tp.name,
           q.stem_html,
           q.solution_html,
           q.passage_id,
           p.title,
           p.body_html,
           q.figure_url,
           q.figure_alt,
           q.figure_caption,
           q.numeric_answer,
           q.numeric_tolerance,
           m.marks_correct,
           m.marks_negative,
           m.partial_per_option,
           coalesce((select jsonb_agg(jsonb_build_object('key', o.option_key, 'html', o.body_html, 'correct', o.is_correct)
                                      order by o.display_order, o.option_key)
                     from question_options o
                     where o.question_id = q.id), '[]'::jsonb),
           q.alternate_answers,
           q.marks_to_all
    from fn_attempts_marking(p_tenant_id, p_test_id) m
    join questions q on q.id = m.question_id
    join subjects su on su.id = q.subject_id
    join topics tp on tp.id = q.topic_id
    left join passages p on p.id = q.passage_id
    order by m.section_order, m.display_order, m.question_id;
end;
$$;

-- The paper of a test as a student sees it: every question with its sections, passage, figure, options
-- and marking. In the order the author set; the service shuffles it for each attempt.
--
-- THIS FUNCTION MUST NEVER RETURN THE ANSWER KEY. It does not read is_correct, solution_html or
-- numeric_answer, alternate_answers or marks_to_all, and the database tests check its columns and its option JSON for them.
-- Options are [{"key":"A","html":"..."}] in the author's order.
select app_drop_routine('fn_attempts_paper');

create function fn_attempts_paper(p_tenant_id uuid, p_test_id uuid)
returns table (
    section_id uuid,
    section_name text,
    section_order integer,
    display_order integer,
    question_id uuid,
    type text,
    stem_html text,
    passage_id uuid,
    passage_title text,
    passage_html text,
    figure_url text,
    figure_alt text,
    figure_caption text,
    options jsonb,
    marks_correct numeric,
    marks_negative numeric,
    partial_per_option numeric,
    max_attempt_questions integer)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select m.section_id,
           ts.name,
           m.section_order,
           m.display_order,
           m.question_id,
           m.type,
           q.stem_html,
           q.passage_id,
           p.title,
           p.body_html,
           q.figure_url,
           q.figure_alt,
           q.figure_caption,
           coalesce((select jsonb_agg(jsonb_build_object('key', o.option_key, 'html', o.body_html)
                                      order by o.display_order, o.option_key)
                     from question_options o
                     where o.question_id = q.id), '[]'::jsonb),
           m.marks_correct,
           m.marks_negative,
           m.partial_per_option,
           ts.max_attempt_questions::integer
    from fn_attempts_marking(p_tenant_id, p_test_id) m
    join questions q on q.id = m.question_id
    join test_sections ts on ts.id = m.section_id
    left join passages p on p.id = q.passage_id
    order by m.section_order, m.display_order, m.question_id;
end;
$$;

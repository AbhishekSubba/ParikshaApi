-- A student's saved questions, newest first, with what the card shows. A bookmark whose result is no longer released
-- (or whose test hides its answers) is left out, so a saved question never gives the answer away early.
-- correct_options is [{"key":"B","html":"..."}] in the author's order; numeric_answer is for a numerical question.
-- alternate_answers are the other accepted answers: [{"html":["...","..."]}] for options, [{"answer":3.1,"tolerance":0}] for numbers.
select app_drop_routine('fn_bookmarks_list');

create function fn_bookmarks_list(p_tenant_id uuid, p_student_id uuid)
returns table (
    id uuid,
    question_id uuid,
    question_type text,
    subject text,
    topic text,
    stem_text text,
    solution_html text,
    test_name text,
    question_number integer,
    outcome text,
    numeric_answer double precision,
    correct_options jsonb,
    alternate_answers jsonb)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select b.id,
           b.question_id,
           q.type,
           su.name,
           tp.name,
           q.stem_text,
           q.solution_html,
           t.name,
           b.question_number::integer,
           coalesce(qr.outcome, 'skipped'),
           q.numeric_answer,
           coalesce((select jsonb_agg(jsonb_build_object('key', o.option_key, 'html', o.body_html)
                                      order by o.display_order, o.option_key)
                     from question_options o
                     where o.question_id = q.id and o.is_correct), '[]'::jsonb),
           coalesce((select jsonb_agg(case when alt.item ? 'keys'
                                           then jsonb_build_object('html', (select jsonb_agg(o.body_html order by o.display_order, o.option_key)
                                                                            from question_options o
                                                                            where o.question_id = q.id
                                                                              and (alt.item -> 'keys') ? o.option_key::text))
                                           else alt.item end
                                      order by alt.ord)
                     from jsonb_array_elements(q.alternate_answers) with ordinality as alt(item, ord)), '[]'::jsonb)
    from bookmarks b
    join attempts a on a.id = b.attempt_id
    join tests t on t.id = a.test_id
    join questions q on q.id = b.question_id
    join subjects su on su.id = q.subject_id
    join topics tp on tp.id = q.topic_id
    left join attempt_question_results qr on qr.attempt_id = b.attempt_id and qr.question_id = b.question_id
    where b.tenant_id = p_tenant_id
      and b.student_id = p_student_id
      and b.deleted_at is null
      and t.show_answers_after_test
      and fn_results_visible(t.results_policy, t.results_published_at,
                             fn_test_effective_status(t.status, t.opens_at, t.closes_at))
    order by b.created_at desc, b.id;
end;
$$;

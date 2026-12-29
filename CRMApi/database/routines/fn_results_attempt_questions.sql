-- How each question of one attempt went, as scored. selected_keys are the question's OWN letters, not the letters
-- the student saw: the review turns them back through the paper seed.
select app_drop_routine('fn_results_attempt_questions');

create function fn_results_attempt_questions(p_tenant_id uuid, p_attempt_id uuid)
returns table (
    question_id uuid,
    section_id uuid,
    outcome text,
    marks numeric,
    counted boolean,
    time_seconds integer,
    selected_keys text[],
    numeric_text text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select q.question_id, q.section_id, q.outcome, q.marks, q.counted, q.time_seconds, q.selected_keys, q.numeric_text
    from attempt_question_results q
    where q.tenant_id = p_tenant_id
      and q.attempt_id = p_attempt_id
    order by q.question_id;
end;
$$;

-- The answers saved so far on one attempt, in the keys the student saw.
select app_drop_routine('fn_attempts_answers');

create function fn_attempts_answers(p_tenant_id uuid, p_attempt_id uuid)
returns table (
    question_id uuid,
    selected_keys text[],
    numeric_text text,
    status text,
    time_spent_seconds integer)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select w.question_id, w.selected_keys, w.numeric_text, w.status, w.time_spent_seconds
    from attempt_answers w
    where w.tenant_id = p_tenant_id
      and w.attempt_id = p_attempt_id
    order by w.question_id;
end;
$$;

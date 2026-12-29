-- The submitted attempts to score again: every one on a test (p_test_id), or every one on a test that contains a
-- question (p_question_id), or both limits at once. Oldest test first, so a long run fixes the earliest results first.
select app_drop_routine('fn_results_rescore_targets');

create function fn_results_rescore_targets(p_tenant_id uuid, p_test_id uuid, p_question_id uuid)
returns table (attempt_id uuid, test_id uuid)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select a.id, a.test_id
    from attempts a
    where a.tenant_id = p_tenant_id
      and a.status = 'submitted'
      and (p_test_id is null or a.test_id = p_test_id)
      and (p_question_id is null
           or exists (select 1 from test_questions tq where tq.test_id = a.test_id and tq.question_id = p_question_id))
    order by a.test_id, a.submitted_at, a.id;
end;
$$;

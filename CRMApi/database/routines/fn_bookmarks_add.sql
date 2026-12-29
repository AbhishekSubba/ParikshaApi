-- Saves a question from a result. Saving the same question twice returns the bookmark that is already saved.
-- code: ok, not_found (not this student's submitted attempt), hidden (the result or its answers are not released),
-- not_in_attempt (the question is not on the attempt's test).
select app_drop_routine('fn_bookmarks_add');

create function fn_bookmarks_add(
    p_tenant_id uuid,
    p_student_id uuid,
    p_attempt_id uuid,
    p_question_id uuid,
    p_question_number integer)
returns table (code text, id uuid)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_test_id uuid;
    v_visible boolean;
    v_show boolean;
    v_id uuid;
begin
    select a.test_id,
           fn_results_visible(t.results_policy, t.results_published_at,
                              fn_test_effective_status(t.status, t.opens_at, t.closes_at)),
           t.show_answers_after_test
    into v_test_id, v_visible, v_show
    from attempts a
    join tests t on t.id = a.test_id
    where a.id = p_attempt_id
      and a.tenant_id = p_tenant_id
      and a.student_id = p_student_id
      and a.status = 'submitted';

    if not found then
        return query select 'not_found'::text, null::uuid;
        return;
    end if;

    if not (v_visible and v_show) then
        return query select 'hidden'::text, null::uuid;
        return;
    end if;

    if not exists (select 1 from test_questions tq where tq.test_id = v_test_id and tq.question_id = p_question_id) then
        return query select 'not_in_attempt'::text, null::uuid;
        return;
    end if;

    insert into bookmarks (tenant_id, student_id, attempt_id, question_id, question_number)
    values (p_tenant_id, p_student_id, p_attempt_id, p_question_id, greatest(coalesce(p_question_number, 0), 0))
    on conflict (student_id, question_id) where deleted_at is null do nothing
    returning bookmarks.id into v_id;

    if v_id is null then
        select b.id into v_id
        from bookmarks b
        where b.student_id = p_student_id and b.question_id = p_question_id and b.deleted_at is null;
    end if;

    return query select 'ok'::text, v_id;
end;
$$;

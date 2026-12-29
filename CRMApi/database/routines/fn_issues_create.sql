-- Records "this question looks wrong" from a student's result. The same student reporting the same question for the
-- same reason twice is one report, and the second call still answers ok.
-- code: ok, not_found (not this student's submitted attempt), hidden (the result is not released), not_in_attempt.
select app_drop_routine('fn_issues_create');

create function fn_issues_create(
    p_tenant_id uuid,
    p_student_id uuid,
    p_attempt_id uuid,
    p_question_id uuid,
    p_category text,
    p_note text)
returns text
language plpgsql
as $$
#variable_conflict use_column
declare
    v_test_id uuid;
    v_visible boolean;
begin
    select a.test_id,
           fn_results_visible(t.results_policy, t.results_published_at,
                              fn_test_effective_status(t.status, t.opens_at, t.closes_at))
    into v_test_id, v_visible
    from attempts a
    join tests t on t.id = a.test_id
    where a.id = p_attempt_id
      and a.tenant_id = p_tenant_id
      and a.student_id = p_student_id
      and a.status = 'submitted';

    if not found then
        return 'not_found';
    end if;

    if not v_visible then
        return 'hidden';
    end if;

    if not exists (select 1 from test_questions tq where tq.test_id = v_test_id and tq.question_id = p_question_id) then
        return 'not_in_attempt';
    end if;

    insert into question_issues (tenant_id, attempt_id, test_id, question_id, student_id, category, note)
    values (p_tenant_id, p_attempt_id, v_test_id, p_question_id, p_student_id, p_category, btrim(p_note))
    on conflict (student_id, question_id, category) where status = 'open' do nothing;

    return 'ok';
end;
$$;

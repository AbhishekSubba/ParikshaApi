-- Submits an attempt: the student pressing Submit, the clock running out, or the sweep.
--
-- It can be called again and again for the same attempt. The first call submits; later calls change
-- nothing and return the same submitted_at, with newly_submitted false. Only a newly submitted attempt
-- should start scoring.
--
-- The final answers in p_answers are kept only while the clock plus the grace allows. After that they are
-- ignored and the attempt is submitted with what was saved before. submitted_at is never later than the
-- deadline. The reason is 'timeout' whenever the deadline has passed. A claimed 'tab-limit' is believed
-- only when the test has a limit and the count has reached it, otherwise it is recorded as 'student'.
--
-- p_student_id null is a system call (the sweep or the scheduled job), which may submit any attempt.
--
-- code: ok, not_found, unknown_question (nothing was submitted; the answers named a question not on the test)
select app_drop_routine('fn_attempts_submit');

create function fn_attempts_submit(
    p_tenant_id uuid,
    p_attempt_id uuid,
    p_student_id uuid,
    p_answers jsonb,
    p_tab_switch_count integer,
    p_reason text,
    p_now timestamptz)
returns table (
    code text,
    submitted_at timestamptz,
    newly_submitted boolean,
    test_id uuid,
    student_id uuid)
language plpgsql
as $$
#variable_conflict use_column
declare
    a record;
    t record;
    v_write text;
    v_tabs integer;
    v_saved boolean := false;
    v_reason text;
    v_at timestamptz;
begin
    select * into a from attempts
    where id = p_attempt_id and tenant_id = p_tenant_id
      and (p_student_id is null or student_id = p_student_id)
    for update;
    if not found then
        return query select 'not_found'::text, null::timestamptz, false, null::uuid, null::uuid;
        return;
    end if;
    if a.status = 'submitted' then
        return query select 'ok'::text, a.submitted_at, false, a.test_id, a.student_id;
        return;
    end if;

    select * into t from tests where id = a.test_id;

    v_tabs := a.tab_switch_count;
    if p_now <= a.deadline_at + make_interval(secs => t.submit_grace_seconds) then
        v_write := fn_attempts_write_answers(p_tenant_id, p_attempt_id, a.test_id, p_answers);
        if v_write <> 'ok' then
            return query select v_write, null::timestamptz, false, null::uuid, null::uuid;
            return;
        end if;
        v_tabs := greatest(a.tab_switch_count, coalesce(p_tab_switch_count, 0));
        v_saved := true;
    end if;

    if v_tabs > a.tab_switch_count then
        insert into attempt_events (attempt_id, tenant_id, kind, detail)
        values (p_attempt_id, p_tenant_id, 'tab_switch',
                jsonb_build_object('from', a.tab_switch_count, 'to', v_tabs));
    end if;

    v_reason := case
        when p_now > a.deadline_at then 'timeout'
        when p_reason = 'tab-limit' and t.tab_switch_limit > 0 and v_tabs >= t.tab_switch_limit then 'tab-limit'
        when p_reason = 'timeout' then 'timeout'
        else 'student'
    end;
    v_at := least(p_now, a.deadline_at);

    update attempts
    set status = 'submitted',
        submitted_at = v_at,
        submit_reason = v_reason,
        tab_switch_count = v_tabs,
        last_saved_at = case when v_saved then p_now else last_saved_at end
    where id = p_attempt_id;

    insert into attempt_events (attempt_id, tenant_id, kind, detail)
    values (p_attempt_id, p_tenant_id, 'submitted',
            jsonb_build_object('reason', v_reason, 'by', case when p_student_id is null then 'system' else 'student' end));

    return query select 'ok'::text, v_at, true, a.test_id, a.student_id;
end;
$$;

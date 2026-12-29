-- Saves the answers of a running attempt. The test screen calls this every few seconds.
--
-- code:
--   ok                saved; saved_at is the time of the save
--   not_found         no such attempt for this student
--   submitted         the attempt is already submitted
--   ended             the clock ran out, and the grace after it too; the service submits the attempt
--   unknown_question  an answer names a question that is not on this test; nothing was saved
--
-- The tab-switch count only goes up. A rise is logged as an event.
select app_drop_routine('fn_attempts_save_answers');

create function fn_attempts_save_answers(
    p_tenant_id uuid,
    p_attempt_id uuid,
    p_student_id uuid,
    p_answers jsonb,
    p_tab_switch_count integer,
    p_now timestamptz)
returns table (code text, saved_at timestamptz)
language plpgsql
as $$
#variable_conflict use_column
declare
    a record;
    v_grace integer;
    v_write text;
    v_tabs integer;
begin
    select * into a from attempts
    where id = p_attempt_id and tenant_id = p_tenant_id and student_id = p_student_id
    for update;
    if not found then
        return query select 'not_found'::text, null::timestamptz;
        return;
    end if;
    if a.status = 'submitted' then
        return query select 'submitted'::text, null::timestamptz;
        return;
    end if;

    select t.submit_grace_seconds into v_grace from tests t where t.id = a.test_id;
    if p_now > a.deadline_at + make_interval(secs => coalesce(v_grace, 0)) then
        return query select 'ended'::text, null::timestamptz;
        return;
    end if;

    v_write := fn_attempts_write_answers(p_tenant_id, p_attempt_id, a.test_id, p_answers);
    if v_write <> 'ok' then
        return query select v_write, null::timestamptz;
        return;
    end if;

    v_tabs := greatest(a.tab_switch_count, coalesce(p_tab_switch_count, 0));
    if v_tabs > a.tab_switch_count then
        insert into attempt_events (attempt_id, tenant_id, kind, detail)
        values (p_attempt_id, p_tenant_id, 'tab_switch',
                jsonb_build_object('from', a.tab_switch_count, 'to', v_tabs));
    end if;

    update attempts
    set last_saved_at = p_now,
        tab_switch_count = v_tabs
    where id = p_attempt_id;

    return query select 'ok'::text, p_now;
end;
$$;

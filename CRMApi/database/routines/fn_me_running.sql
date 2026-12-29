-- The test a student is in the middle of: the latest running attempt that still has time (the grace included).
-- answered counts the questions with an answer saved. minutes_left rounds up.
select app_drop_routine('fn_me_running');

create function fn_me_running(p_tenant_id uuid, p_student_id uuid, p_now timestamptz)
returns table (attempt_id uuid, test_id uuid, test_name text, answered integer, total_questions integer, minutes_left integer)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select a.id,
           a.test_id,
           t.name,
           (select count(*)::integer from attempt_answers w
            where w.attempt_id = a.id and w.status in ('answered', 'answered-marked')),
           t.question_count::integer,
           greatest(0, ceil(extract(epoch from (a.deadline_at - p_now)) / 60.0))::integer
    from attempts a
    join tests t on t.id = a.test_id
    where a.tenant_id = p_tenant_id
      and a.student_id = p_student_id
      and a.status = 'in_progress'
      and a.deadline_at + make_interval(secs => t.submit_grace_seconds) > p_now
    order by a.started_at desc
    limit 1;
end;
$$;

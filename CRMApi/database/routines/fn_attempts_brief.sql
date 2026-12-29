-- What the "before you begin" screen needs about a test for one student. Returns no row for an unknown test.
-- status is the stored status: the service hides a draft or archived test as if it did not exist.
-- window_state is decided at p_now: not_open (not published, or not opened yet), open, or closed.
-- running_attempt_id is the sitting in progress, last_attempt_id the most recent submitted one.
-- Whether this student is ALLOWED in (subscription, free test, batch) is not known here: the service asks
-- fn_tests_access_context for that and combines the two.
select app_drop_routine('fn_attempts_brief');

create function fn_attempts_brief(p_tenant_id uuid, p_test_id uuid, p_student_id uuid, p_now timestamptz)
returns table (
    test_id uuid,
    name text,
    status text,
    series_label text,
    opens_at timestamptz,
    closes_at timestamptz,
    duration_minutes integer,
    total_questions integer,
    total_marks numeric,
    timing_mode text,
    warn_on_tab_switch boolean,
    tab_switch_limit integer,
    languages text[],
    max_attempts integer,
    window_state text,
    attempts_used integer,
    running_attempt_id uuid,
    last_attempt_id uuid)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select t.id,
           t.name,
           t.status,
           coalesce(s.name, e.name),
           t.opens_at,
           t.closes_at,
           t.duration_minutes::integer,
           (select count(*)::integer from test_questions tq where tq.test_id = t.id),
           t.total_marks,
           t.timing_mode,
           t.warn_on_tab_switch,
           t.tab_switch_limit::integer,
           t.languages,
           t.max_attempts::integer,
           case
               when t.status not in ('scheduled', 'live', 'closed') then 'not_open'
               when t.status = 'closed' or (t.closes_at is not null and t.closes_at <= p_now) then 'closed'
               when t.opens_at is null or t.opens_at > p_now then 'not_open'
               else 'open'
           end,
           (select count(*)::integer from attempts a
            where a.test_id = t.id and a.student_id = p_student_id),
           (select a.id from attempts a
            where a.test_id = t.id and a.student_id = p_student_id and a.status = 'in_progress'),
           (select a.id from attempts a
            where a.test_id = t.id and a.student_id = p_student_id and a.status = 'submitted'
            order by a.attempt_no desc
            limit 1)
    from tests t
    join exams e on e.id = t.exam_id
    left join test_series s on s.id = t.series_id
    where t.id = p_test_id
      and t.tenant_id = p_tenant_id
      and t.deleted_at is null;
end;
$$;

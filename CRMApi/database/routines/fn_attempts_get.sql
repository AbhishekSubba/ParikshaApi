-- One attempt with what the session needs about its test. p_student_id limits the lookup to that student's
-- own attempt; pass null for a system call such as the sweep. Returns no row when there is no such attempt.
-- series_label is the series name, or the exam name for a test that is in no series.
select app_drop_routine('fn_attempts_get');

create function fn_attempts_get(p_tenant_id uuid, p_attempt_id uuid, p_student_id uuid)
returns table (
    attempt_id uuid,
    test_id uuid,
    student_id uuid,
    test_name text,
    series_label text,
    status text,
    language text,
    started_at timestamptz,
    deadline_at timestamptz,
    submitted_at timestamptz,
    submit_reason text,
    attempt_no integer,
    duration_minutes integer,
    timing_mode text,
    tab_switch_count integer,
    warn_on_tab_switch boolean,
    tab_switch_limit integer,
    shuffle_questions boolean,
    shuffle_options boolean,
    submit_grace_seconds integer,
    paper_seed bigint)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select a.id,
           a.test_id,
           a.student_id,
           t.name,
           coalesce(s.name, e.name),
           a.status,
           a.language,
           a.started_at,
           a.deadline_at,
           a.submitted_at,
           a.submit_reason,
           a.attempt_no::integer,
           t.duration_minutes::integer,
           t.timing_mode,
           a.tab_switch_count,
           t.warn_on_tab_switch,
           t.tab_switch_limit::integer,
           t.shuffle_questions,
           t.shuffle_options,
           t.submit_grace_seconds::integer,
           a.paper_seed
    from attempts a
    join tests t on t.id = a.test_id
    join exams e on e.id = t.exam_id
    left join test_series s on s.id = t.series_id
    where a.id = p_attempt_id
      and a.tenant_id = p_tenant_id
      and (p_student_id is null or a.student_id = p_student_id);
end;
$$;

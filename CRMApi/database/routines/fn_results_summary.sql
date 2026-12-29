-- One attempt with its test, the release rules and, when it has been scored, its totals. p_student_id limits it to
-- that student's own attempt; null is a system call. Returns no row when there is no such attempt.
-- results_visible is whether the student may see the result now (fn_results_visible). scored is false for an attempt
-- that has not been scored yet.
select app_drop_routine('fn_results_summary');

create function fn_results_summary(p_tenant_id uuid, p_attempt_id uuid, p_student_id uuid)
returns table (
    attempt_id uuid,
    test_id uuid,
    student_id uuid,
    test_name text,
    series_id uuid,
    series_label text,
    series_name text,
    status text,
    submit_reason text,
    language text,
    attempt_no integer,
    started_at timestamptz,
    submitted_at timestamptz,
    tab_switch_count integer,
    duration_minutes integer,
    paper_seed bigint,
    shuffle_questions boolean,
    shuffle_options boolean,
    show_answers_after_test boolean,
    results_visible boolean,
    scored boolean,
    is_ranked boolean,
    score numeric,
    max_score numeric,
    marks_gained numeric,
    marks_lost numeric,
    total_questions integer,
    attempted integer,
    correct integer,
    partial integer,
    wrong integer,
    skipped integer,
    accuracy numeric,
    time_taken_seconds integer)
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
           t.series_id,
           coalesce(s.name, e.name),
           coalesce(s.name, e.name),
           a.status,
           a.submit_reason,
           a.language,
           a.attempt_no::integer,
           a.started_at,
           a.submitted_at,
           a.tab_switch_count,
           t.duration_minutes::integer,
           a.paper_seed,
           t.shuffle_questions,
           t.shuffle_options,
           t.show_answers_after_test,
           fn_results_visible(t.results_policy, t.results_published_at,
                              fn_test_effective_status(t.status, t.opens_at, t.closes_at)),
           r.attempt_id is not null,
           coalesce(r.is_ranked, false),
           r.score,
           r.max_score,
           r.marks_gained,
           r.marks_lost,
           r.total_questions::integer,
           r.attempted::integer,
           r.correct::integer,
           r.partial::integer,
           r.wrong::integer,
           r.skipped::integer,
           r.accuracy,
           r.time_taken_seconds
    from attempts a
    join tests t on t.id = a.test_id
    join exams e on e.id = t.exam_id
    left join test_series s on s.id = t.series_id
    left join attempt_results r on r.attempt_id = a.id
    where a.id = p_attempt_id
      and a.tenant_id = p_tenant_id
      and (p_student_id is null or a.student_id = p_student_id);
end;
$$;

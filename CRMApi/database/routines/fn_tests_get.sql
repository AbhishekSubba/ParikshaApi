-- The header of one test. status is what the test is right now; stored_status is what is saved.
-- Returns no row for an unknown test.
select app_drop_routine('fn_tests_get');

create function fn_tests_get(p_tenant_id uuid, p_id uuid)
returns table (
    id uuid,
    series_id uuid,
    series_name text,
    exam_code text,
    family text,
    name text,
    kind text,
    instructions_html text,
    duration_minutes integer,
    question_count integer,
    total_marks numeric,
    status text,
    stored_status text,
    opens_at timestamptz,
    closes_at timestamptz,
    end_at_window_close boolean,
    access_mode text,
    languages text[],
    timing_mode text,
    shuffle_questions boolean,
    shuffle_options boolean,
    warn_on_tab_switch boolean,
    tab_switch_limit integer,
    show_answers_after_test boolean,
    allow_pause boolean,
    max_attempts integer,
    submit_grace_seconds integer,
    results_policy text,
    registered integer,
    updated_by_name text,
    review_status text,
    review_note text,
    reviewed_by_name text,
    submitted_at timestamptz,
    exam_year integer,
    paper_no integer)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select t.id,
           t.series_id,
           s.name,
           e.code,
           e.family,
           t.name,
           t.kind,
           t.instructions_html,
           t.duration_minutes::integer,
           t.question_count::integer,
           t.total_marks,
           fn_test_effective_status(t.status, t.opens_at, t.closes_at),
           t.status,
           t.opens_at,
           t.closes_at,
           t.end_at_window_close,
           t.access_mode,
           t.languages,
           t.timing_mode,
           t.shuffle_questions,
           t.shuffle_options,
           t.warn_on_tab_switch,
           t.tab_switch_limit::integer,
           t.show_answers_after_test,
           t.allow_pause,
           t.max_attempts::integer,
           t.submit_grace_seconds::integer,
           t.results_policy,
           fn_test_registered_count(t.id),
           coalesce(u.full_name, ''),
           t.review_status,
           t.review_note,
           coalesce(rv.full_name, ''),
           t.submitted_at,
           t.exam_year::integer,
           t.paper_no::integer
    from tests t
    join exams e on e.id = t.exam_id
    left join test_series s on s.id = t.series_id
    left join users u on u.id = coalesce(t.updated_by, t.created_by)
    left join users rv on rv.id = t.reviewed_by
    where t.id = p_id
      and t.tenant_id = p_tenant_id
      and t.deleted_at is null;
end;
$$;

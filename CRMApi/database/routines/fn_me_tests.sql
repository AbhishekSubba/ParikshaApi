-- The tests of one student, with their own state on each. A test is listed when it is in a series the student holds (a subscription or a plan),
-- or when the student has an attempt on it (a free test, or a series that has since run out).
--
-- status: in-progress (an attempt is running), completed (an attempt is submitted), live (open now), upcoming (not open yet).
-- A closed test the student never sat is left out. attempt_id is the running attempt, else the latest submitted one.
-- score and percentile are filled only for a completed test whose results have been released. The percentile is the
-- NTA one: 100 x (first attempts with a score equal to or lower, this attempt counted) / (first attempts, this one counted).
-- p_series_id limits the list to one series; null lists all.
select app_drop_routine('fn_me_tests');

create function fn_me_tests(p_student_id uuid, p_series_id uuid, p_now timestamptz)
returns table (
    id uuid,
    series_id uuid,
    series_label text,
    name text,
    kind text,
    status text,
    opens_at timestamptz,
    duration_minutes integer,
    total_marks numeric,
    attempt_id uuid,
    score numeric,
    percentile numeric)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    with mine as (
        select t.id as test_id,
               t.series_id as test_series_id,
               t.name as test_name,
               t.kind as test_kind,
               t.opens_at as test_opens_at,
               t.duration_minutes::integer as test_duration,
               t.total_marks as test_total_marks,
               t.results_policy,
               t.results_published_at,
               fn_test_effective_status(t.status, t.opens_at, t.closes_at) as eff,
               coalesce(s.name, e.name) as label,
               (select a.id from attempts a
                where a.test_id = t.id and a.student_id = p_student_id and a.status = 'in_progress' limit 1) as running_id,
               (select a.id from attempts a
                where a.test_id = t.id and a.student_id = p_student_id and a.status = 'submitted'
                order by a.attempt_no desc limit 1) as last_id
        from tests t
        join exams e on e.id = t.exam_id
        left join test_series s on s.id = t.series_id
        where t.deleted_at is null
          and t.status in ('scheduled', 'live', 'closed', 'archived')
          and (p_series_id is null or t.series_id = p_series_id)
          and (exists (select 1
                       from series_subscriptions u
                       where u.student_id = p_student_id
                         and u.series_id = t.series_id
                         and u.status = 'active'
                         and u.valid_from <= p_now
                         and u.valid_until > p_now)
               or fn_student_plan_until(p_student_id, t.series_id, p_now) is not null
               or exists (select 1 from attempts a where a.test_id = t.id and a.student_id = p_student_id))
    )
    select m.test_id,
           m.test_series_id,
           m.label,
           m.test_name,
           m.test_kind,
           (case when m.running_id is not null then 'in-progress'
                 when m.last_id is not null then 'completed'
                 when m.eff = 'live' then 'live'
                 else 'upcoming' end)::text,
           m.test_opens_at,
           m.test_duration,
           m.test_total_marks,
           coalesce(m.running_id, m.last_id),
           r.score,
           pc.p
    from mine m
    left join attempt_results r
           on r.attempt_id = m.last_id
          and m.running_id is null
          and fn_results_visible(m.results_policy, m.results_published_at, m.eff)
    left join lateral (
        select round(100.0 * (count(*) filter (where o.score <= r.score) + 1) / (count(*) + 1), 4) as p
        from attempt_results o
        where o.test_id = m.test_id
          and o.is_ranked
          and o.attempt_id <> r.attempt_id
    ) pc on r.attempt_id is not null
    where m.running_id is not null
       or m.last_id is not null
       or m.eff in ('live', 'scheduled')
    order by m.test_opens_at nulls last, m.test_name, m.test_id;
end;
$$;

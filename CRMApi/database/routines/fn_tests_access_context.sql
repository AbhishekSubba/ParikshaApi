-- Everything the service needs to decide whether a student may start a test now. Returns no row for an
-- unknown test. is_free is true for a free test, for the free tests of its exam (fn_exam_free_tests) and for every test of a published
-- previous-year series. subscription_valid_until is set when the student holds the series, by a subscription or by a plan.
select app_drop_routine('fn_tests_access_context');

create function fn_tests_access_context(p_test_id uuid, p_student_id uuid)
returns table (
    test_id uuid,
    series_id uuid,
    access_mode text,
    status text,
    opens_at timestamptz,
    closes_at timestamptz,
    duration_minutes integer,
    end_at_window_close boolean,
    max_attempts integer,
    submit_grace_seconds integer,
    is_free boolean,
    subscription_valid_until timestamptz,
    in_batch boolean)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select t.id,
           t.series_id,
           t.access_mode,
           fn_test_effective_status(t.status, t.opens_at, t.closes_at),
           t.opens_at,
           t.closes_at,
           t.duration_minutes::integer,
           t.end_at_window_close,
           t.max_attempts::integer,
           t.submit_grace_seconds::integer,
           (t.access_mode = 'free')
               or exists (select 1 from test_series py
                          where py.id = t.series_id and py.kind = 'previous-year' and py.status = 'published' and py.deleted_at is null)
               or exists (select 1 from fn_exam_free_tests(t.exam_id) f where f.test_id = t.id),
           greatest(
               (select u.valid_until
                from series_subscriptions u
                where u.student_id = p_student_id
                  and u.series_id = t.series_id
                  and u.status = 'active'
                  and u.valid_from <= now()
                  and u.valid_until > now()
                order by u.valid_until desc
                limit 1),
               fn_student_plan_until(p_student_id, t.series_id, now())),
           fn_test_batch_access(t.id, p_student_id)
    from tests t
    where t.id = p_test_id
      and t.deleted_at is null;
end;
$$;

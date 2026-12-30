-- Everything the service needs to decide whether a student may start a test now. Returns no row for an
-- unknown test. is_free is true for a free test, and for the first free_test_count tests of its series by
-- opening date, and for every test of a published previous-year series. subscription_valid_until is set when the student holds an active subscription to the series.
select app_drop_routine('fn_tests_access_context');

create function fn_tests_access_context(p_tenant_id uuid, p_test_id uuid, p_student_id uuid)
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
               or (t.series_id is not null
                   and t.opens_at is not null
                   and (select count(*)
                        from tests t2
                        where t2.series_id = t.series_id
                          and t2.deleted_at is null
                          and t2.status in ('scheduled', 'live', 'closed')
                          and (t2.opens_at, t2.name, t2.id) < (t.opens_at, t.name, t.id))
                       < coalesce((select s.free_test_count from test_series s where s.id = t.series_id), 0)),
           (select u.valid_until
            from series_subscriptions u
            where u.student_id = p_student_id
              and u.series_id = t.series_id
              and u.status = 'active'
              and u.valid_from <= now()
              and u.valid_until > now()
            order by u.valid_until desc
            limit 1),
           fn_test_batch_access(p_tenant_id, t.id, p_student_id)
    from tests t
    where t.id = p_test_id
      and t.tenant_id = p_tenant_id
      and t.deleted_at is null;
end;
$$;

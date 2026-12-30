-- The headline numbers of a test that has finished, for every student or for the students of one batch. Only the first
-- attempt of each student counts (is_ranked). Times and dates are India time.
--
-- code: ok, not_found, not_finished (the test is still open or has not opened) or no_batch (no such batch).
-- registered is the students who started the test. attempted is the students who submitted it.
select app_drop_routine('fn_analytics_summary');

create function fn_analytics_summary(p_tenant_id uuid, p_test_id uuid, p_batch_id uuid)
returns table (
    code text,
    test_name text,
    held_on date,
    registered integer,
    attempted integer,
    total_marks numeric,
    average_score numeric,
    median_score numeric,
    highest_score numeric,
    topper_name text,
    topper_city text,
    median_time_seconds integer,
    duration_minutes integer)
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_name text;
    v_total numeric;
    v_duration integer;
    v_opens timestamptz;
    v_status text;
    v_registered integer;
    v_attempted integer;
    v_avg numeric;
    v_median numeric;
    v_high numeric;
    v_time integer;
    v_topper text;
    v_city text;
begin
    select t.name, t.total_marks, t.duration_minutes::integer, t.opens_at,
           fn_test_effective_status(t.status, t.opens_at, t.closes_at)
    into v_name, v_total, v_duration, v_opens, v_status
    from tests t
    where t.id = p_test_id and t.tenant_id = p_tenant_id and t.deleted_at is null;

    if not found then
        return query select 'not_found'::text, ''::text, current_date, 0, 0, 0::numeric, 0::numeric, 0::numeric, 0::numeric,
                            ''::text, ''::text, 0, 0;
        return;
    end if;

    if v_status not in ('closed', 'archived') then
        return query select 'not_finished'::text, v_name, current_date, 0, 0, v_total, 0::numeric, 0::numeric, 0::numeric,
                            ''::text, ''::text, 0, v_duration;
        return;
    end if;

    if p_batch_id is not null and not fn_batch_exists(p_tenant_id, p_batch_id) then
        return query select 'no_batch'::text, v_name, current_date, 0, 0, v_total, 0::numeric, 0::numeric, 0::numeric,
                            ''::text, ''::text, 0, v_duration;
        return;
    end if;

    select count(distinct a.student_id)::integer
    into v_registered
    from attempts a
    join users u on u.id = a.student_id and u.role <> 'Guest'
    where a.tenant_id = p_tenant_id
      and a.test_id = p_test_id
      and (p_batch_id is null or a.student_id in (select s.student_id from fn_batch_students(p_tenant_id, p_batch_id) s));

    select count(*)::integer,
           coalesce(round(avg(r.score), 2), 0),
           coalesce(round((percentile_cont(0.5) within group (order by r.score))::numeric, 2), 0),
           coalesce(max(r.score), 0),
           coalesce(round((percentile_cont(0.5) within group (order by r.time_taken_seconds))::numeric)::integer, 0)
    into v_attempted, v_avg, v_median, v_high, v_time
    from attempt_results r
    where r.tenant_id = p_tenant_id
      and r.test_id = p_test_id
      and r.is_ranked
      and (p_batch_id is null or r.student_id in (select s.student_id from fn_batch_students(p_tenant_id, p_batch_id) s));

    select u.full_name, coalesce(btrim(sp.city), '')
    into v_topper, v_city
    from attempt_results r
    join users u on u.id = r.student_id
    left join student_profiles sp on sp.user_id = r.student_id
    where r.tenant_id = p_tenant_id
      and r.test_id = p_test_id
      and r.is_ranked
      and (p_batch_id is null or r.student_id in (select s.student_id from fn_batch_students(p_tenant_id, p_batch_id) s))
    order by r.score desc, r.time_taken_seconds, r.submitted_at, r.attempt_id
    limit 1;

    return query select 'ok'::text,
                        v_name,
                        coalesce((v_opens at time zone 'Asia/Kolkata')::date, current_date),
                        v_registered,
                        v_attempted,
                        v_total,
                        v_avg,
                        v_median,
                        v_high,
                        coalesce(v_topper, ''),
                        coalesce(v_city, ''),
                        v_time,
                        v_duration;
end;
$$;

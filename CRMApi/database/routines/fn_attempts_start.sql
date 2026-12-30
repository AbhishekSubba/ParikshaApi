-- Starts a sitting, or hands back the one already running.
--
-- Whether the student may sit this test (subscription, free test, batch) is decided by the service before
-- this runs. This function decides the rest, under one lock per student and test, so two taps on Start make
-- one attempt: the window, the attempts used, the language, and the deadline.
--
-- The answer is the code, the attempt (when there is one), its deadline and the grace after it, which the
-- service needs to schedule the automatic submit.
--
-- code:
--   ok               a new attempt was started
--   resumed          a sitting is already running; attempt_id is that one
--   running_expired  a sitting is running but its time has gone; the service submits it, then starts again
--   not_found        no such test
--   not_open         the test has not opened yet (or is not published)
--   closed           the window has closed
--   limit_reached    the student has used all the attempts
--   empty            the test has no questions
--   language         the test is not offered in that language
--   guest_not_allowed  a visitor who has not signed in may only take previous-year papers
--   guest_limit        the visitor has started as many papers as fn_guest_paper_limit() allows
select app_drop_routine('fn_attempts_start');

create function fn_attempts_start(
    p_tenant_id uuid,
    p_test_id uuid,
    p_student_id uuid,
    p_language text,
    p_now timestamptz)
returns table (code text, attempt_id uuid, deadline_at timestamptz, grace_seconds integer)
language plpgsql
as $$
#variable_conflict use_column
declare
    t record;
    v_running record;
    v_used integer;
    v_deadline timestamptz;
    v_id uuid;
begin
    -- One start at a time for this student and test.
    perform pg_advisory_xact_lock(hashtextextended(p_test_id::text || ':' || p_student_id::text, 11));

    select * into t from tests
    where id = p_test_id and tenant_id = p_tenant_id and deleted_at is null;
    if not found then
        return query select 'not_found'::text, null::uuid, null::timestamptz, null::integer;
        return;
    end if;

    select * into v_running from attempts
    where test_id = p_test_id and student_id = p_student_id and status = 'in_progress';
    if found then
        if p_now > v_running.deadline_at then
            return query select 'running_expired'::text, v_running.id, v_running.deadline_at, t.submit_grace_seconds::integer;
        else
            insert into attempt_events (attempt_id, tenant_id, kind, detail)
            values (v_running.id, p_tenant_id, 'resumed', '{}');
            return query select 'resumed'::text, v_running.id, v_running.deadline_at, t.submit_grace_seconds::integer;
        end if;
        return;
    end if;

    -- Only a scheduled or live test can be sat, and only inside its window.
    if t.status not in ('scheduled', 'live', 'closed') then
        return query select 'not_open'::text, null::uuid, null::timestamptz, null::integer;
        return;
    end if;
    if t.status = 'closed' or (t.closes_at is not null and t.closes_at <= p_now) then
        return query select 'closed'::text, null::uuid, null::timestamptz, null::integer;
        return;
    end if;
    if t.opens_at is null or t.opens_at > p_now then
        return query select 'not_open'::text, null::uuid, null::timestamptz, null::integer;
        return;
    end if;

    select count(*)::integer into v_used from attempts
    where test_id = p_test_id and student_id = p_student_id;
    if v_used >= t.max_attempts then
        return query select 'limit_reached'::text, null::uuid, null::timestamptz, null::integer;
        return;
    end if;

    if not exists (select 1 from test_questions where test_id = p_test_id) then
        return query select 'empty'::text, null::uuid, null::timestamptz, null::integer;
        return;
    end if;
    if not (p_language = any (t.languages)) then
        return query select 'language'::text, null::uuid, null::timestamptz, null::integer;
        return;
    end if;

    -- A browser that has not signed in: previous-year papers only, and only so many of them. The second lock is per visitor, so two
    -- papers started at the same moment are counted one after the other.
    if exists (select 1 from users g where g.id = p_student_id and g.tenant_id = p_tenant_id and g.role = 'Guest') then
        perform pg_advisory_xact_lock(hashtextextended('guest:' || p_student_id::text, 12));

        if t.access_mode = 'batches'
           or not exists (select 1 from test_series s
                          where s.id = t.series_id and s.kind = 'previous-year' and s.status = 'published' and s.deleted_at is null) then
            return query select 'guest_not_allowed'::text, null::uuid, null::timestamptz, null::integer;
            return;
        end if;

        if v_used = 0 and (select count(distinct a.test_id) from attempts a
                           where a.student_id = p_student_id and a.tenant_id = p_tenant_id) >= fn_guest_paper_limit() then
            return query select 'guest_limit'::text, null::uuid, null::timestamptz, null::integer;
            return;
        end if;
    end if;

    v_deadline := p_now + make_interval(mins => t.duration_minutes);
    if t.end_at_window_close and t.closes_at is not null then
        v_deadline := least(v_deadline, t.closes_at);
    end if;

    insert into attempts (tenant_id, test_id, student_id, attempt_no, language, status,
                          started_at, deadline_at, paper_seed)
    values (p_tenant_id, p_test_id, p_student_id, v_used + 1, p_language, 'in_progress',
            p_now, v_deadline,
            ('x' || substr(md5(gen_random_uuid()::text || clock_timestamp()::text), 1, 16))::bit(64)::bigint)
    returning id into v_id;

    insert into attempt_events (attempt_id, tenant_id, kind, detail)
    values (v_id, p_tenant_id, 'started', jsonb_build_object('attemptNo', v_used + 1));

    return query select 'ok'::text, v_id, v_deadline, t.submit_grace_seconds::integer;
end;
$$;

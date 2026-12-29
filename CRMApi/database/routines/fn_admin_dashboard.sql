-- The numbers on the admin home screen, in one row. Weeks and months are India time.
--   tests_this_week   tests that are live, or open within the next 7 days
--   attempt_rate      the share of students who took the tests that opened in the last 7 days
--   attempt_rate_prev the same for the 7 days before that
--   revenue_this_month, new_enrolments   from series subscriptions created this month (Module 6 adds fees and refunds)
select app_drop_routine('fn_admin_dashboard');

create function fn_admin_dashboard(p_tenant_id uuid, p_now timestamptz)
returns table (
    active_students integer,
    joined_this_month integer,
    tests_this_week integer,
    live_now integer,
    scheduled integer,
    attempt_rate numeric,
    attempt_rate_prev numeric,
    revenue_this_month numeric,
    new_enrolments integer)
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_today timestamptz := date_trunc('day', p_now at time zone 'Asia/Kolkata') at time zone 'Asia/Kolkata';
    v_month timestamptz := date_trunc('month', p_now at time zone 'Asia/Kolkata') at time zone 'Asia/Kolkata';
begin
    return query
    select (select count(*)::integer from users u
            where u.tenant_id = p_tenant_id and u.role = 'Student' and u.status = 'active' and u.deleted_at is null),
           (select count(*)::integer from users u
            where u.tenant_id = p_tenant_id and u.role = 'Student' and u.deleted_at is null and u.created_at >= v_month),
           (select count(*)::integer from tests t
            where t.tenant_id = p_tenant_id and t.deleted_at is null
              and (fn_test_effective_status(t.status, t.opens_at, t.closes_at) = 'live'
                   or (fn_test_effective_status(t.status, t.opens_at, t.closes_at) = 'scheduled'
                       and t.opens_at >= v_today and t.opens_at < v_today + interval '7 days'))),
           (select count(*)::integer from tests t
            where t.tenant_id = p_tenant_id and t.deleted_at is null
              and fn_test_effective_status(t.status, t.opens_at, t.closes_at) = 'live'),
           (select count(*)::integer from tests t
            where t.tenant_id = p_tenant_id and t.deleted_at is null
              and fn_test_effective_status(t.status, t.opens_at, t.closes_at) = 'scheduled'),
           fn_admin_attempt_rate(p_tenant_id, p_now - interval '7 days', p_now),
           fn_admin_attempt_rate(p_tenant_id, p_now - interval '14 days', p_now - interval '7 days'),
           (select coalesce(sum(s.amount_paid), 0) from series_subscriptions s
            where s.tenant_id = p_tenant_id and s.source = 'purchase' and s.created_at >= v_month),
           (select count(*)::integer from series_subscriptions s
            where s.tenant_id = p_tenant_id and s.status <> 'revoked' and s.created_at >= v_month);
end;
$$;

-- Of the students who could take the tests that opened between p_from and p_to, the share (0 to 100) who did.
-- Who could: every active student for a free test or one with no series, otherwise the students who held a
-- subscription to the series when the test opened. A student who took a free test without a subscription is counted
-- as one who could, so the share never goes past 100. Zero when no test opened.
select app_drop_routine('fn_admin_attempt_rate');

create function fn_admin_attempt_rate(p_tenant_id uuid, p_from timestamptz, p_to timestamptz)
returns numeric
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_students integer;
    v_eligible bigint;
    v_attempted bigint;
begin
    select count(*)::integer into v_students
    from users u
    where u.tenant_id = p_tenant_id and u.role = 'Student' and u.status = 'active' and u.deleted_at is null;

    select coalesce(sum(case when t.access_mode = 'free' or t.series_id is null
                             then v_students
                             else (select count(distinct s.student_id)
                                   from series_subscriptions s
                                   where s.series_id = t.series_id
                                     and s.status <> 'revoked'
                                     and s.valid_from <= t.opens_at
                                     and s.valid_until > t.opens_at) end), 0),
           coalesce(sum((select count(distinct a.student_id) from attempts a join users u on u.id = a.student_id and u.role <> 'Guest' where a.test_id = t.id)), 0)
    into v_eligible, v_attempted
    from tests t
    where t.tenant_id = p_tenant_id
      and t.deleted_at is null
      and t.status in ('scheduled', 'live', 'closed', 'archived')
      and t.opens_at >= p_from
      and t.opens_at < p_to;

    if v_eligible <= 0 then
        return 0;
    end if;

    return least(100, round(100.0 * v_attempted / v_eligible, 2));
end;
$$;

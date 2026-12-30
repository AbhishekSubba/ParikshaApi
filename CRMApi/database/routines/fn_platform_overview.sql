-- The numbers on the SuperAdmin's home screen, in one row. Deleted things are not counted. People are counted by role.
select app_drop_routine('fn_platform_overview');

create function fn_platform_overview(p_tenant_id uuid, p_now timestamptz)
returns table (
    admins integer,
    teachers integer,
    counsellors integer,
    accounts integer,
    students integer,
    students_this_week integer,
    guests_this_week integer,
    test_series integer,
    previous_year_series integer,
    tests_draft integer,
    tests_to_check integer,
    tests_approved integer,
    tests_scheduled integer,
    tests_live integer,
    questions integer,
    attempts_this_week integer,
    open_leads integer,
    teacher_applications integer)
language sql
stable
as $$
    with people as (
        select u.role, u.created_at from users u where u.tenant_id = p_tenant_id and u.deleted_at is null
    ),
    papers as (
        select t.review_status, fn_test_effective_status(t.status, t.opens_at, t.closes_at) as eff
        from tests t
        where t.tenant_id = p_tenant_id and t.deleted_at is null
    )
    select (select count(*) from people where role = 'Admin')::integer,
           (select count(*) from people where role = 'Teacher')::integer,
           (select count(*) from people where role = 'Counsellor')::integer,
           (select count(*) from people where role = 'Accounts')::integer,
           (select count(*) from people where role = 'Student')::integer,
           (select count(*) from people where role = 'Student' and created_at > p_now - interval '7 days')::integer,
           (select count(*) from people where role = 'Guest' and created_at > p_now - interval '7 days')::integer,
           (select count(*) from test_series s where s.tenant_id = p_tenant_id and s.deleted_at is null and s.status = 'published' and s.kind = 'test-series')::integer,
           (select count(*) from test_series s where s.tenant_id = p_tenant_id and s.deleted_at is null and s.status = 'published' and s.kind = 'previous-year')::integer,
           (select count(*) from papers where eff = 'draft' and review_status in ('draft', 'changes-requested'))::integer,
           (select count(*) from papers where eff = 'draft' and review_status = 'submitted')::integer,
           (select count(*) from papers where eff = 'draft' and review_status = 'approved')::integer,
           (select count(*) from papers where eff = 'scheduled')::integer,
           (select count(*) from papers where eff = 'live')::integer,
           (select count(*) from questions q where q.tenant_id = p_tenant_id and q.deleted_at is null)::integer,
           (select count(*) from attempts a where a.tenant_id = p_tenant_id and a.started_at > p_now - interval '7 days')::integer,
           (select count(*) from leads l where l.tenant_id = p_tenant_id and l.deleted_at is null and l.stage not in ('admitted', 'lost'))::integer,
           (select count(*) from people where role = 'Applicant')::integer
$$;

-- 0017 One platform: a single organisation for all of India, the role Admin, the checking step for tests, previous-year papers
-- and visitors who have not signed in.
--
-- On an existing database run ONLY this file (as pariksha_migrator), then 03_routines.sql. It keeps every row.
-- It stops, and changes nothing, when the database holds more than one institute: which one stays is a decision for a person.

set app.platform = 'on';

do $$
begin
    if (select count(*) from tenants where deleted_at is null) > 1 then
        raise exception 'This database holds more than one institute. Pariksha is now one platform. Set deleted_at on the institutes you do not keep, then run this file again.';
    end if;
end
$$;

-- ------------------------------------------------------------ The platform itself
-- The one row of tenants is the platform. The demo institute of earlier versions becomes it.
update tenants
set slug = 'pariksha', name = 'Pariksha', legal_name = 'Pariksha'
where slug = 'demo-institute' and deleted_at is null;

-- ------------------------------------------------------------ Roles
alter table users drop constraint ck_users_role;
alter table users drop constraint ck_users_role_tenant;

update users set role = 'Admin' where role = 'InstituteAdmin';

-- The SuperAdmin used to stand outside the institutes. Now everyone belongs to the one platform.
update users
set tenant_id = (select t.id from tenants t where t.deleted_at is null)
where tenant_id is null;

-- Guest is not a role anyone is given: it is a browser that tries papers without signing in.
alter table users add constraint ck_users_role
    check (role in ('SuperAdmin', 'Admin', 'Teacher', 'Counsellor', 'Accounts', 'Student', 'Guest'));
-- Only a SuperAdmin made before the platform row existed may lack it. fn_platform_ensure fills it in.
alter table users add constraint ck_users_role_tenant check (tenant_id is not null or role = 'SuperAdmin');

-- ------------------------------------------------------------ Two kinds of series
-- previous-year papers are free for everyone, and the only ones a visitor can take without signing in.
alter table test_series add column kind text not null default 'test-series';
alter table test_series add constraint ck_test_series_kind check (kind in ('test-series', 'previous-year'));
alter table test_series add constraint ck_test_series_previous_year_free check (kind <> 'previous-year' or price = 0);

-- ------------------------------------------------------------ Checking a test before it goes live
-- draft -> submitted -> approved, or changes-requested and round again. status (draft, scheduled, live, closed) stays as it was.
alter table tests add column review_status text not null default 'draft';
alter table tests add column review_note text null;
alter table tests add column submitted_by uuid null references users (id);
alter table tests add column submitted_at timestamptz null;
alter table tests add column reviewed_by uuid null references users (id);
alter table tests add column reviewed_at timestamptz null;

-- Tests that students can already see were published under the old rules.
update tests set review_status = 'approved' where status <> 'draft';

alter table tests add constraint ck_tests_review_status
    check (review_status in ('draft', 'submitted', 'changes-requested', 'approved'));
alter table tests add constraint ck_tests_review_note check (review_note is null or length(review_note) <= 1000);
-- The last line of defence: whatever the code does, a test nobody approved cannot reach a student.
alter table tests add constraint ck_tests_live_is_approved check (status = 'draft' or review_status = 'approved');

create index ix_tests_review on tests (tenant_id, review_status) where deleted_at is null and status = 'draft';
create index ix_tests_submitted_by on tests (submitted_by) where submitted_by is not null;
create index ix_tests_reviewed_by on tests (reviewed_by) where reviewed_by is not null;

-- ------------------------------------------------------------ Visitors who have not signed in
-- One row for each browser. The browser keeps a random key, and only its hash is stored here. The person behind it is a users row
-- with the role Guest and no real name or email, so attempts and scores work the same way for them.
create table guests (
    user_id             uuid            primary key references users (id),
    tenant_id           uuid            not null references tenants (id),
    key_hash            bytea           not null,
    created_ip          inet            null,
    last_seen_at        timestamptz     not null default now(),
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now()
);

create unique index ux_guests_key_hash on guests (key_hash);
create index ix_guests_tenant_id on guests (tenant_id);

create trigger trg_guests_updated_at
    before update on guests
    for each row execute function trg_set_updated_at();

alter table guests enable row level security;
alter table guests force row level security;

create policy guests_tenant_isolation on guests
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on guests to pariksha_app;

-- ------------------------------------------------------------ Routines that managed many institutes
do $$
begin
    perform app_drop_routine('fn_tenants_create');
    perform app_drop_routine('fn_tenants_list');
    perform app_drop_routine('fn_tenants_count');
    perform app_drop_routine('fn_tenants_update_platform');
end
$$;

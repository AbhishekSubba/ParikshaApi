-- 0024 Yearly exam plans: three more exams, a number of free tests for each exam, the plans an Admin sells, who holds one, and a log of changes.
--
-- On an existing database run ONLY this file (as pariksha_migrator) after 0023, then 03_routines.sql, before the new API starts.
-- It keeps every row. From then on every exam has 5 free tests, whatever free_test_count its series had.

set app.platform = 'on';

-- SSC CHSL, Bank Clerk and Railway (RRB NTPC). Railway papers draw on the SSC question bank, so it is in that family.
insert into exams (code, family, name, short_name, display_order) values
    ('ssc-chsl',   'ssc',     'SSC CHSL Tier 1',    'SSC CHSL',   7),
    ('bank-clerk', 'banking', 'Bank Clerk Prelims', 'Bank Clerk', 8),
    ('rrb-ntpc',   'ssc',     'Railway RRB NTPC CBT 1', 'RRB NTPC', 9);

-- The first tests of an exam, by opening date, that anyone signed in can take for free.
alter table exams add column free_test_count smallint not null default 5;
alter table exams add constraint ck_exams_free_tests check (free_test_count between 0 and 100);
grant update (free_test_count) on exams to pariksha_app;

-- A plan opens everything it holds for validity_months from the day a student gets it. It is switched off, never deleted.
create table exam_plans (
    id                  uuid            primary key default gen_random_uuid(),
    name                text            not null,
    summary             text            not null default '',
    -- Rupees, GST included.
    price               numeric(12,2)   not null,
    validity_months     smallint        not null default 12,
    is_on_sale          boolean         not null default false,
    created_by          uuid            null references users (id),
    updated_by          uuid            null references users (id),
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    constraint ck_exam_plans_name check (length(btrim(name)) between 1 and 80),
    constraint ck_exam_plans_price check (price > 0),
    constraint ck_exam_plans_validity check (validity_months between 1 and 60)
);

create unique index ux_exam_plans_name on exam_plans (lower(name));

create trigger trg_exam_plans_updated_at
    before update on exam_plans
    for each row execute function trg_set_updated_at();

grant select, insert, update on exam_plans to pariksha_app;

-- What a plan holds: a whole exam (every test series of it, also ones added later) or one series.
create table exam_plan_items (
    id                  uuid            primary key default gen_random_uuid(),
    plan_id             uuid            not null references exam_plans (id),
    exam_id             uuid            null references exams (id),
    series_id           uuid            null references test_series (id),
    -- For a combo card: how many of the exam's free tests it names. Empty means all of them.
    free_tests          smallint        null,
    position            smallint        not null,
    created_at          timestamptz     not null default now(),

    constraint ck_exam_plan_items_one check ((exam_id is null) <> (series_id is null)),
    constraint ck_exam_plan_items_free check (free_tests is null or free_tests between 0 and 100),
    constraint ux_exam_plan_items_exam unique (plan_id, exam_id),
    constraint ux_exam_plan_items_series unique (plan_id, series_id)
);

create index ix_exam_plan_items_series_id on exam_plan_items (series_id) where series_id is not null;

-- The items of a plan nobody holds yet are replaced together, so this table allows DELETE.
grant select, insert, delete on exam_plan_items to pariksha_app;

-- One row for each time a student gets a plan, with what they paid then.
create table student_plans (
    id                  uuid            primary key default gen_random_uuid(),
    student_id          uuid            not null references users (id),
    plan_id             uuid            not null references exam_plans (id),
    source              text            not null,
    -- Filled when online payment for plans exists.
    payment_id          uuid            null references payments (id),
    price_paid          numeric(12,2)   not null,
    valid_from          timestamptz     not null,
    valid_until         timestamptz     not null,
    status              text            not null default 'active',
    given_by            uuid            null references users (id),
    revoked_by          uuid            null references users (id),
    revoked_at          timestamptz     null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    constraint ck_student_plans_source check (source in ('purchase', 'manual')),
    constraint ck_student_plans_status check (status in ('active', 'revoked')),
    constraint ck_student_plans_dates check (valid_until > valid_from),
    constraint ck_student_plans_paid check (price_paid >= 0)
);

create index ix_student_plans_student on student_plans (student_id) where status = 'active';
create index ix_student_plans_plan on student_plans (plan_id, created_at desc);

create trigger trg_student_plans_updated_at
    before update on student_plans
    for each row execute function trg_set_updated_at();

-- What was bought never changes: only a plan taken away is marked.
grant select, insert on student_plans to pariksha_app;
grant update (status, revoked_by, revoked_at) on student_plans to pariksha_app;

-- Every change to a plan, a free test number or a student's plan. Add only: the application may not change or delete a row.
create table exam_plan_changes (
    seq                 bigint          generated always as identity primary key,
    action              text            not null,
    plan_id             uuid            null references exam_plans (id),
    student_id          uuid            null references users (id),
    -- What was changed, in words: the plan's name, or the exam's.
    subject             text            not null,
    old_value           jsonb           null,
    new_value           jsonb           null,
    changed_by          uuid            null references users (id),
    created_at          timestamptz     not null default now(),

    constraint ck_exam_plan_changes_action check (action in ('plan-created', 'plan-updated', 'free-tests-changed', 'plan-given', 'plan-taken-away'))
);

grant select, insert on exam_plan_changes to pariksha_app;

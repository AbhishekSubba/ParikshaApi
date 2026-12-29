-- 0010 Test series, coupons, tests, sections, marking rules and access.
--
-- Module 6 creates batches and payments. Until then test_batches.batch_id, batch_series.batch_id and
-- series_subscriptions.payment_id are plain uuid columns. Module 6's script adds their foreign keys.
--
-- A test moves draft -> scheduled -> live -> closed -> archived. The routines work out "live" and
-- "closed" from opens_at and closes_at, so a test is never wrong by more than the job interval.

create table test_series (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    exam_id             uuid            not null references exams (id),
    slug                text            not null,
    name                text            not null,
    tagline             text            not null default '',
    description_html    text            not null default '',
    cover_url           text            null,
    -- The bullet points on the series page.
    features            text[]          not null default '{}',
    status              text            not null default 'draft',
    price               numeric(12,2)   not null,
    mrp                 numeric(12,2)   not null,
    validity_months     smallint        not null,
    -- The first tests of the series, by opening date, that anyone signed in can take for free.
    free_test_count     smallint        not null default 0,
    display_order       smallint        not null default 0,
    published_at        timestamptz     null,
    created_by          uuid            null references users (id),
    updated_by          uuid            null references users (id),
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null,

    constraint ck_test_series_status check (status in ('draft', 'published', 'archived')),
    constraint ck_test_series_slug check (slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$' and length(slug) <= 80),
    constraint ck_test_series_name check (length(btrim(name)) between 3 and 120),
    constraint ck_test_series_money check (price >= 0 and mrp >= 0 and price <= mrp),
    constraint ck_test_series_validity check (validity_months between 1 and 60),
    constraint ck_test_series_free check (free_test_count between 0 and 500)
);

create unique index ux_test_series_slug on test_series (tenant_id, slug) where deleted_at is null;
create index ix_test_series_list on test_series (tenant_id, status, display_order) where deleted_at is null;
create index ix_test_series_exam_id on test_series (exam_id);
create index ix_test_series_created_by on test_series (created_by) where created_by is not null;
create index ix_test_series_updated_by on test_series (updated_by) where updated_by is not null;

create trigger trg_test_series_updated_at
    before update on test_series
    for each row execute function trg_set_updated_at();

alter table test_series enable row level security;
alter table test_series force row level security;

create policy test_series_tenant_isolation on test_series
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on test_series to pariksha_app;

create table series_coupons (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    -- Empty means the coupon works on any series of the institute.
    series_id           uuid            null references test_series (id),
    code                text            not null,
    kind                text            not null,
    value               numeric(12,2)   not null,
    max_uses            integer         null,
    used_count          integer         not null default 0,
    starts_at           timestamptz     null,
    -- The first moment the coupon no longer works.
    ends_at             timestamptz     null,
    active              boolean         not null default true,
    created_by          uuid            null references users (id),
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null,

    constraint ck_series_coupons_code check (code = upper(code) and code ~ '^[A-Z0-9_-]{3,20}$'),
    constraint ck_series_coupons_kind check (kind in ('percent', 'amount')),
    constraint ck_series_coupons_value check (value > 0 and (kind <> 'percent' or value <= 90)),
    constraint ck_series_coupons_uses check (max_uses is null or max_uses >= 1),
    constraint ck_series_coupons_used check (used_count >= 0),
    constraint ck_series_coupons_dates check (starts_at is null or ends_at is null or ends_at > starts_at)
);

create unique index ux_series_coupons_code on series_coupons (tenant_id, code) where deleted_at is null;
create index ix_series_coupons_series_id on series_coupons (series_id) where series_id is not null;
create index ix_series_coupons_created_by on series_coupons (created_by) where created_by is not null;

create trigger trg_series_coupons_updated_at
    before update on series_coupons
    for each row execute function trg_set_updated_at();

alter table series_coupons enable row level security;
alter table series_coupons force row level security;

create policy series_coupons_tenant_isolation on series_coupons
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on series_coupons to pariksha_app;

create table tests (
    id                      uuid            primary key default gen_random_uuid(),
    tenant_id               uuid            not null references tenants (id),
    series_id               uuid            null references test_series (id),
    exam_id                 uuid            not null references exams (id),
    name                    text            not null,
    -- full: the whole exam pattern. sectional: one whole section. chapter: part of one section.
    kind                    text            not null default 'full',
    instructions_html       text            not null default '',
    duration_minutes        smallint        not null,
    question_count          smallint        not null default 0,
    total_marks             numeric(8,2)    not null default 0,
    status                  text            not null default 'draft',
    opens_at                timestamptz     null,
    closes_at               timestamptz     null,
    -- When set, an attempt ends at closes_at even if that is earlier than started_at + duration.
    end_at_window_close     boolean         not null default false,
    access_mode             text            not null default 'series',
    languages               text[]          not null default '{en}',
    -- overall: one clock. sectional: each section has its own clock and locks when it ends.
    timing_mode             text            not null default 'overall',
    shuffle_questions       boolean         not null default true,
    shuffle_options         boolean         not null default true,
    warn_on_tab_switch      boolean         not null default true,
    -- After this many warnings the attempt ends by itself. 0 means never.
    tab_switch_limit        smallint        not null default 3,
    show_answers_after_test boolean         not null default true,
    allow_pause             boolean         not null default false,
    max_attempts            smallint        not null default 1,
    submit_grace_seconds    smallint        not null default 10,
    results_policy          text            not null default 'immediate',
    results_published_at    timestamptz     null,
    published_at            timestamptz     null,
    created_by              uuid            null references users (id),
    updated_by              uuid            null references users (id),
    created_at              timestamptz     not null default now(),
    updated_at              timestamptz     not null default now(),
    deleted_at              timestamptz     null,

    constraint ck_tests_name check (length(btrim(name)) between 3 and 160),
    constraint ck_tests_kind check (kind in ('full', 'chapter', 'sectional')),
    constraint ck_tests_status check (status in ('draft', 'scheduled', 'live', 'closed', 'archived')),
    constraint ck_tests_access_mode check (access_mode in ('free', 'series', 'batches')),
    constraint ck_tests_timing_mode check (timing_mode in ('overall', 'sectional')),
    constraint ck_tests_results_policy check (results_policy in ('immediate', 'after_window', 'manual')),
    constraint ck_tests_languages check (languages <@ array['en', 'hi']::text[]),
    constraint ck_tests_duration check (duration_minutes between 1 and 600),
    constraint ck_tests_counts check (question_count >= 0 and total_marks >= 0),
    constraint ck_tests_window check (closes_at is null or opens_at is null or closes_at > opens_at),
    constraint ck_tests_scheduled_needs_opens check (status in ('draft', 'archived') or opens_at is not null),
    constraint ck_tests_attempts check (max_attempts between 1 and 20),
    constraint ck_tests_grace check (submit_grace_seconds between 0 and 120),
    constraint ck_tests_tab_limit check (tab_switch_limit between 0 and 20)
);

create index ix_tests_list on tests (tenant_id, status, opens_at) where deleted_at is null;
create index ix_tests_series_id on tests (series_id) where series_id is not null;
create index ix_tests_exam_id on tests (exam_id);
create index ix_tests_created_by on tests (created_by) where created_by is not null;
create index ix_tests_updated_by on tests (updated_by) where updated_by is not null;
-- The status job looks for tests whose time has come.
create index ix_tests_sync on tests (opens_at, closes_at) where deleted_at is null and status in ('scheduled', 'live');

create trigger trg_tests_updated_at
    before update on tests
    for each row execute function trg_set_updated_at();

alter table tests enable row level security;
alter table tests force row level security;

create policy tests_tenant_isolation on tests
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on tests to pariksha_app;

create table test_sections (
    id                      uuid            primary key default gen_random_uuid(),
    tenant_id               uuid            not null references tenants (id),
    test_id                 uuid            not null references tests (id),
    name                    text            not null,
    -- The subject the questions come from, as the bank names it. "General Studies" takes any subject.
    subject_name            text            not null,
    display_order           smallint        not null,
    -- How many questions the section needs.
    question_count          smallint        not null,
    -- A clock for this section alone. Empty means the test has one shared clock.
    duration_minutes        smallint        null,
    -- For "answer any 5 of 10": how many of the questions count. Empty means all of them.
    max_attempt_questions   smallint        null,
    created_at              timestamptz     not null default now(),
    updated_at              timestamptz     not null default now(),

    constraint ck_test_sections_name check (length(btrim(name)) between 1 and 120),
    constraint ck_test_sections_count check (question_count between 1 and 300),
    constraint ck_test_sections_duration check (duration_minutes is null or duration_minutes between 1 and 600),
    constraint ck_test_sections_max_attempt check (max_attempt_questions is null or max_attempt_questions between 1 and question_count),
    constraint uq_test_sections_order unique (test_id, display_order),
    constraint uq_test_sections_id_test unique (id, test_id)
);

create index ix_test_sections_tenant_id on test_sections (tenant_id);

create trigger trg_test_sections_updated_at
    before update on test_sections
    for each row execute function trg_set_updated_at();

alter table test_sections enable row level security;
alter table test_sections force row level security;

create policy test_sections_tenant_isolation on test_sections
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

-- The sections of a test that has not opened are replaced together, so this table allows DELETE.
-- trg_test_structure_guard below refuses any change once the test has opened.
grant select, insert, update, delete on test_sections to pariksha_app;

create table test_section_rules (
    id                          uuid            primary key default gen_random_uuid(),
    tenant_id                   uuid            not null references tenants (id),
    section_id                  uuid            not null references test_sections (id),
    question_type               text            not null,
    marks_correct               numeric(6,2)    not null,
    -- Marks lost for a wrong answer, written as a positive number.
    marks_negative              numeric(6,2)    not null default 0,
    unattempted_marks           numeric(6,2)    not null default 0,
    -- For multiple-answer questions, as in JEE Advanced.
    partial_marking             boolean         not null default false,
    partial_marks_per_option    numeric(6,2)    null,
    created_at                  timestamptz     not null default now(),
    updated_at                  timestamptz     not null default now(),

    constraint ck_test_section_rules_type check (question_type in ('single', 'multiple', 'numerical', 'passage')),
    constraint ck_test_section_rules_marks check (marks_correct >= 0 and marks_correct <= 100 and marks_negative >= 0 and marks_negative <= 100),
    constraint ck_test_section_rules_partial check (partial_marking or partial_marks_per_option is null),
    constraint uq_test_section_rules unique (section_id, question_type)
);

create index ix_test_section_rules_tenant_id on test_section_rules (tenant_id);

create trigger trg_test_section_rules_updated_at
    before update on test_section_rules
    for each row execute function trg_set_updated_at();

alter table test_section_rules enable row level security;
alter table test_section_rules force row level security;

create policy test_section_rules_tenant_isolation on test_section_rules
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update, delete on test_section_rules to pariksha_app;

create table test_questions (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    test_id             uuid            not null references tests (id),
    section_id          uuid            not null,
    question_id         uuid            not null references questions (id),
    display_order       smallint        not null,
    -- Set only to override the section rule for this one question.
    marks_correct       numeric(6,2)    null,
    marks_negative      numeric(6,2)    null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    constraint ck_test_questions_marks check (
        (marks_correct is null or (marks_correct >= 0 and marks_correct <= 100))
        and (marks_negative is null or (marks_negative >= 0 and marks_negative <= 100))),
    constraint uq_test_questions_question unique (test_id, question_id),
    -- A question goes in a section of its own test.
    constraint fk_test_questions_section foreign key (section_id, test_id) references test_sections (id, test_id)
);

create index ix_test_questions_section on test_questions (section_id, display_order);
create index ix_test_questions_question_id on test_questions (question_id);
create index ix_test_questions_tenant_id on test_questions (tenant_id);

create trigger trg_test_questions_updated_at
    before update on test_questions
    for each row execute function trg_set_updated_at();

alter table test_questions enable row level security;
alter table test_questions force row level security;

create policy test_questions_tenant_isolation on test_questions
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update, delete on test_questions to pariksha_app;

create table test_batches (
    tenant_id           uuid            not null references tenants (id),
    test_id             uuid            not null references tests (id),
    -- Module 6 adds the foreign key to batches.
    batch_id            uuid            not null,
    created_at          timestamptz     not null default now(),

    primary key (test_id, batch_id)
);

create index ix_test_batches_batch_id on test_batches (batch_id);
create index ix_test_batches_tenant_id on test_batches (tenant_id);

alter table test_batches enable row level security;
alter table test_batches force row level security;

create policy test_batches_tenant_isolation on test_batches
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, delete on test_batches to pariksha_app;

create table batch_series (
    tenant_id           uuid            not null references tenants (id),
    -- Module 6 adds the foreign key to batches.
    batch_id            uuid            not null,
    series_id           uuid            not null references test_series (id),
    created_at          timestamptz     not null default now(),

    primary key (batch_id, series_id)
);

create index ix_batch_series_series_id on batch_series (series_id);
create index ix_batch_series_tenant_id on batch_series (tenant_id);

alter table batch_series enable row level security;
alter table batch_series force row level security;

create policy batch_series_tenant_isolation on batch_series
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, delete on batch_series to pariksha_app;

create table series_subscriptions (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    student_id          uuid            not null references users (id),
    series_id           uuid            not null references test_series (id),
    source              text            not null,
    -- Module 6 adds the foreign key to payments.
    payment_id          uuid            null,
    coupon_id           uuid            null references series_coupons (id),
    -- What the student paid for this series, GST included. Zero for a batch, manual or gift grant.
    amount_paid         numeric(12,2)   not null default 0,
    valid_from          timestamptz     not null,
    valid_until         timestamptz     not null,
    status              text            not null default 'active',
    created_by          uuid            null references users (id),
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    constraint ck_series_subscriptions_source check (source in ('purchase', 'batch', 'manual', 'gift')),
    constraint ck_series_subscriptions_status check (status in ('active', 'expired', 'revoked')),
    constraint ck_series_subscriptions_dates check (valid_until > valid_from),
    constraint ck_series_subscriptions_paid check (amount_paid >= 0)
);

-- A student has one active subscription for a series. Buying again extends it.
create unique index ux_series_subscriptions_active on series_subscriptions (student_id, series_id) where status = 'active';
create index ix_series_subscriptions_student on series_subscriptions (student_id, status);
create index ix_series_subscriptions_series on series_subscriptions (series_id, status);
create index ix_series_subscriptions_tenant_id on series_subscriptions (tenant_id, created_at);
create index ix_series_subscriptions_payment_id on series_subscriptions (payment_id) where payment_id is not null;
create index ix_series_subscriptions_coupon_id on series_subscriptions (coupon_id) where coupon_id is not null;
create index ix_series_subscriptions_created_by on series_subscriptions (created_by) where created_by is not null;

create trigger trg_series_subscriptions_updated_at
    before update on series_subscriptions
    for each row execute function trg_set_updated_at();

alter table series_subscriptions enable row level security;
alter table series_subscriptions force row level security;

create policy series_subscriptions_tenant_isolation on series_subscriptions
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on series_subscriptions to pariksha_app;

-- Once a test has opened, its sections, marking rules and questions are frozen, so results never
-- change under students. The routines check this first and give a friendly error. The trigger is the
-- last line of defence and raises PK020 (TEST_LOCKED).
create function fn_test_is_open(p_test_id uuid)
returns boolean
language sql
stable
as $$
    select coalesce(
        (select t.status in ('live', 'closed', 'archived')
                or (t.status = 'scheduled' and t.opens_at is not null and t.opens_at <= now())
         from tests t
         where t.id = p_test_id),
        false)
$$;

create function trg_test_structure_guard()
returns trigger
language plpgsql
as $$
declare
    v_test_id uuid;
begin
    if tg_table_name = 'test_section_rules' then
        select s.test_id into v_test_id
        from test_sections s
        where s.id = coalesce(new.section_id, old.section_id);
    else
        v_test_id := coalesce(new.test_id, old.test_id);
    end if;

    if v_test_id is not null and fn_test_is_open(v_test_id) then
        raise exception 'This test is open or finished, so its questions and marking can no longer change.'
            using errcode = 'PK020';
    end if;

    return coalesce(new, old);
end;
$$;

create trigger trg_test_sections_guard
    before insert or update or delete on test_sections
    for each row execute function trg_test_structure_guard();

create trigger trg_test_section_rules_guard
    before insert or update or delete on test_section_rules
    for each row execute function trg_test_structure_guard();

create trigger trg_test_questions_guard
    before insert or update or delete on test_questions
    for each row execute function trg_test_structure_guard();

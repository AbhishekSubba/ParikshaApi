-- 0013 Batches, leads and follow-ups (Module 6).
--
-- A batch is a class group an institute runs. A student is in one batch at a time. A lead is a family that
-- asked about admission. The counsellor works the lead from "new" to "admitted" or "lost", writes down every
-- call and note on a timeline, and books follow-ups.
--
-- Module 3 made test_batches.batch_id and batch_series.batch_id plain uuid columns because batches did not exist.
-- This script adds their foreign keys. Rows that point at no batch can only come from tests, so they are removed
-- first. The migrator is subject to row-level security like everyone else, so the script says it works for the
-- whole platform for the length of the script.

set app.platform = 'on';

create table batches (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    name                text            not null,
    family              text            not null,
    schedule            text            not null default '',
    teacher_name        text            not null default '',
    seats               integer         not null,
    fee_per_student     numeric(12,2)   not null,
    starts_on           date            not null,
    created_by          uuid            null references users (id),
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null,

    constraint ck_batches_name check (length(btrim(name)) between 2 and 80),
    constraint ck_batches_family check (family in ('jee', 'neet', 'upsc', 'ssc', 'banking')),
    constraint ck_batches_seats check (seats between 1 and 5000),
    constraint ck_batches_fee check (fee_per_student >= 0 and fee_per_student <= 10000000)
);

create unique index ux_batches_name on batches (tenant_id, lower(name)) where deleted_at is null;
create index ix_batches_list on batches (tenant_id, starts_on desc) where deleted_at is null;
create index ix_batches_created_by on batches (created_by) where created_by is not null;

create trigger trg_batches_updated_at
    before update on batches
    for each row execute function trg_set_updated_at();

alter table batches enable row level security;
alter table batches force row level security;

create policy batches_tenant_isolation on batches
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on batches to pariksha_app;


-- Who is in a batch. A student who moves keeps the old row, with left_on set, so the history stays.
create table batch_students (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    batch_id            uuid            not null references batches (id),
    student_id          uuid            not null references users (id),
    joined_on           date            not null default ((now() at time zone 'Asia/Kolkata')::date),
    left_on             date            null,
    added_by            uuid            null references users (id),
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    constraint ck_batch_students_dates check (left_on is null or left_on >= joined_on)
);

create unique index ux_batch_students_member on batch_students (batch_id, student_id) where left_on is null;
-- A student is in one batch at a time.
create unique index ux_batch_students_one_batch on batch_students (student_id) where left_on is null;
create index ix_batch_students_batch on batch_students (batch_id, joined_on desc) where left_on is null;
create index ix_batch_students_tenant on batch_students (tenant_id);
create index ix_batch_students_added_by on batch_students (added_by) where added_by is not null;

create trigger trg_batch_students_updated_at
    before update on batch_students
    for each row execute function trg_set_updated_at();

alter table batch_students enable row level security;
alter table batch_students force row level security;

create policy batch_students_tenant_isolation on batch_students
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on batch_students to pariksha_app;


-- The two Module 3 link tables now point at real batches.
delete from test_batches tb where not exists (select 1 from batches b where b.id = tb.batch_id);
delete from batch_series bs where not exists (select 1 from batches b where b.id = bs.batch_id);

alter table test_batches
    add constraint fk_test_batches_batch foreign key (batch_id) references batches (id);
alter table batch_series
    add constraint fk_batch_series_batch foreign key (batch_id) references batches (id);


create table leads (
    id                      uuid            primary key default gen_random_uuid(),
    tenant_id               uuid            not null references tenants (id),
    name                    text            not null,
    -- Ten digits, no country code. Compared as it is stored.
    phone                   text            not null,
    email                   text            null,
    email_key               text            null,
    city                    text            not null default '',
    parent_name             text            null,
    exam_id                 uuid            not null references exams (id),
    -- Null for exams that run every year, such as SSC CGL.
    target_year             smallint        null,
    level                   text            not null,
    source                  text            not null,
    referred_by             text            null,
    preferred_batch         text            null,
    stage                   text            not null default 'new',
    lost_reason             text            null,
    lost_note               text            null,
    counsellor_id           uuid            not null references users (id),
    whatsapp_opt_in         boolean         not null default false,
    -- The fee quote. payable = course_fee less the scholarship; admission_payment is paid on the day of admission.
    course_fee              numeric(12,2)   not null,
    scholarship_percent     numeric(5,2)    not null default 0,
    admission_payment       numeric(12,2)   not null,
    instalment_count        smallint        not null default 1,
    admitted_student_id     uuid            null references users (id),
    admitted_at             timestamptz     null,
    created_by              uuid            null references users (id),
    created_at              timestamptz     not null default now(),
    updated_at              timestamptz     not null default now(),
    deleted_at              timestamptz     null,

    constraint ck_leads_name check (length(btrim(name)) between 2 and 120),
    constraint ck_leads_phone check (phone ~ '^[6-9][0-9]{9}$'),
    constraint ck_leads_email_key check ((email is null) = (email_key is null)),
    constraint ck_leads_stage check (stage in ('new', 'contacted', 'demo-booked', 'negotiation', 'admitted', 'lost')),
    constraint ck_leads_level check (level in ('class-11', 'class-12', 'dropper', 'graduate')),
    constraint ck_leads_source check (source in ('instagram', 'facebook', 'website', 'walk-in', 'referral', 'google')),
    constraint ck_leads_lost_reason check (
        lost_reason is null or lost_reason in ('another-institute', 'fees-too-high', 'not-interested', 'unreachable', 'moved-city', 'other')),
    -- A lead has a reason exactly when it is lost.
    constraint ck_leads_lost check ((stage = 'lost') = (lost_reason is not null)),
    -- A lead is admitted exactly when it has a student.
    constraint ck_leads_admitted check ((stage = 'admitted') = (admitted_student_id is not null)),
    constraint ck_leads_target_year check (target_year is null or target_year between 2000 and 2100),
    constraint ck_leads_fee check (course_fee > 0 and course_fee <= 10000000),
    constraint ck_leads_scholarship check (scholarship_percent between 0 and 100),
    constraint ck_leads_instalments check (instalment_count between 1 and 12),
    constraint ck_leads_admission_payment check (admission_payment > 0 and admission_payment <= course_fee)
);

-- A phone number is one family. The same number cannot be on two live leads of an institute.
create unique index ux_leads_phone on leads (tenant_id, phone) where deleted_at is null;
create index ix_leads_board on leads (tenant_id, stage, created_at desc) where deleted_at is null;
create index ix_leads_counsellor on leads (counsellor_id) where deleted_at is null;
create index ix_leads_exam_id on leads (exam_id);
create index ix_leads_email_key on leads (tenant_id, email_key) where email_key is not null and deleted_at is null;
create index ix_leads_admitted_student on leads (admitted_student_id) where admitted_student_id is not null;
create index ix_leads_created_by on leads (created_by) where created_by is not null;

create trigger trg_leads_updated_at
    before update on leads
    for each row execute function trg_set_updated_at();

alter table leads enable row level security;
alter table leads force row level security;

create policy leads_tenant_isolation on leads
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on leads to pariksha_app;

-- Module 1 left student_profiles.lead_id without a foreign key until leads existed.
alter table student_profiles
    add constraint fk_student_profiles_lead foreign key (lead_id) references leads (id);


-- The timeline of a lead. Written once, never changed.
create table lead_events (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    lead_id             uuid            not null references leads (id),
    code                text            not null,
    -- What the screen needs to write the title: from and to, outcome and minutes, template, payable, kind, source.
    params              jsonb           not null default '{}'::jsonb,
    body                text            null,
    by_user_id          uuid            null references users (id),
    by_name             text            not null,
    at                  timestamptz     not null default clock_timestamp(),

    constraint ck_lead_events_code check (code in
        ('created', 'stage-changed', 'note', 'call', 'whatsapp-sent', 'quote-updated', 'follow-up-scheduled', 'follow-up-done')),
    constraint ck_lead_events_body check (body is null or length(body) <= 2000)
);

create index ix_lead_events_lead on lead_events (lead_id, at desc);
create index ix_lead_events_tenant on lead_events (tenant_id);
create index ix_lead_events_by_user on lead_events (by_user_id) where by_user_id is not null;

alter table lead_events enable row level security;
alter table lead_events force row level security;

create policy lead_events_tenant_isolation on lead_events
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert on lead_events to pariksha_app;


create table follow_ups (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    lead_id             uuid            not null references leads (id),
    counsellor_id       uuid            not null references users (id),
    kind                text            not null,
    due_at              timestamptz     not null,
    note                text            not null default '',
    done                boolean         not null default false,
    done_at             timestamptz     null,
    created_by          uuid            null references users (id),
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    constraint ck_follow_ups_kind check (kind in ('call', 'chat', 'visit', 'demo-class')),
    constraint ck_follow_ups_note check (length(note) <= 600),
    constraint ck_follow_ups_done check (done = (done_at is not null))
);

-- The board and the "due now" list read the open ones by time.
create index ix_follow_ups_open on follow_ups (tenant_id, due_at) where not done;
create index ix_follow_ups_lead on follow_ups (lead_id, due_at);
create index ix_follow_ups_counsellor on follow_ups (counsellor_id, due_at) where not done;
create index ix_follow_ups_created_by on follow_ups (created_by) where created_by is not null;

create trigger trg_follow_ups_updated_at
    before update on follow_ups
    for each row execute function trg_set_updated_at();

alter table follow_ups enable row level security;
alter table follow_ups force row level security;

create policy follow_ups_tenant_isolation on follow_ups
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on follow_ups to pariksha_app;


-- Who looked at a full phone number. A phone number is personal data, so every look is written down.
create table lead_phone_reveals (
    id                  bigint          generated always as identity primary key,
    tenant_id           uuid            not null references tenants (id),
    lead_id             uuid            not null references leads (id),
    user_id             uuid            not null references users (id),
    at                  timestamptz     not null default now()
);

create index ix_lead_phone_reveals_lead on lead_phone_reveals (lead_id, at desc);
create index ix_lead_phone_reveals_user on lead_phone_reveals (user_id, at desc);
create index ix_lead_phone_reveals_tenant on lead_phone_reveals (tenant_id);

alter table lead_phone_reveals enable row level security;
alter table lead_phone_reveals force row level security;

create policy lead_phone_reveals_tenant_isolation on lead_phone_reveals
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert on lead_phone_reveals to pariksha_app;

set app.platform = '';

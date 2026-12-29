-- 0007 Exams and taxonomy.
-- exams is a platform list that every institute shares, so it has no tenant_id and no row-level security.
-- subjects and topics belong to one institute. A subject belongs to one exam family, because
-- "Physics" for JEE and "Physics" for NEET have different topics.
-- teacher_subjects limits what a teacher may edit. A teacher with no rows is not limited.

create table exams (
    id                  uuid            primary key default gen_random_uuid(),
    code                text            not null,
    family              text            not null,
    name                text            not null,
    short_name          text            not null,
    display_order       smallint        not null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    constraint ck_exams_code check (code ~ '^[a-z0-9]+(-[a-z0-9]+)*$'),
    constraint ck_exams_family check (family in ('jee', 'neet', 'upsc', 'ssc', 'banking'))
);

create unique index ux_exams_code on exams (code);

create trigger trg_exams_updated_at
    before update on exams
    for each row execute function trg_set_updated_at();

insert into exams (code, family, name, short_name, display_order) values
    ('jee-main',      'jee',     'JEE Main',                                  'JEE Main',     1),
    ('jee-advanced',  'jee',     'JEE Advanced',                              'JEE Advanced', 2),
    ('neet-ug',       'neet',    'NEET UG',                                   'NEET UG',      3),
    ('upsc-prelims',  'upsc',    'UPSC Prelims, General Studies Paper 1',     'UPSC Prelims', 4),
    ('ssc-cgl',       'ssc',     'SSC CGL Tier 1',                            'SSC CGL',      5),
    ('bank-po',       'banking', 'Bank PO Prelims',                           'Bank PO',      6);

-- Read only for the API. Changing the list is a migration.
grant select on exams to pariksha_app;

-- Module 1 left this column without a foreign key until exams existed.
alter table student_profiles
    add constraint fk_student_profiles_target_exam foreign key (target_exam_id) references exams (id);

create table subjects (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    family              text            not null,
    name                text            not null,
    display_order       integer         not null default 0,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null,

    constraint ck_subjects_family check (family in ('jee', 'neet', 'upsc', 'ssc', 'banking')),
    constraint ck_subjects_name check (length(btrim(name)) between 1 and 80),
    -- Lets a question point at (subject, family) so its family can never disagree with its subject's.
    constraint uq_subjects_id_family unique (id, family)
);

create unique index ux_subjects_name on subjects (tenant_id, family, lower(name)) where deleted_at is null;

create trigger trg_subjects_updated_at
    before update on subjects
    for each row execute function trg_set_updated_at();

alter table subjects enable row level security;
alter table subjects force row level security;

create policy subjects_tenant_isolation on subjects
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on subjects to pariksha_app;

create table topics (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    subject_id          uuid            not null references subjects (id),
    name                text            not null,
    display_order       integer         not null default 0,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null,

    constraint ck_topics_name check (length(btrim(name)) between 1 and 120),
    -- Lets a question point at (topic, subject) so its topic always belongs to its subject.
    constraint uq_topics_id_subject unique (id, subject_id)
);

-- The React app names topics by their text, so a name is unique inside its subject.
create unique index ux_topics_name on topics (subject_id, lower(name)) where deleted_at is null;
create index ix_topics_tenant_id on topics (tenant_id);

create trigger trg_topics_updated_at
    before update on topics
    for each row execute function trg_set_updated_at();

alter table topics enable row level security;
alter table topics force row level security;

create policy topics_tenant_isolation on topics
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on topics to pariksha_app;

create table teacher_subjects (
    teacher_id          uuid            not null references users (id),
    subject_id          uuid            not null references subjects (id),
    tenant_id           uuid            not null references tenants (id),
    created_at          timestamptz     not null default now(),

    primary key (teacher_id, subject_id)
);

create index ix_teacher_subjects_tenant_id on teacher_subjects (tenant_id);
create index ix_teacher_subjects_subject_id on teacher_subjects (subject_id);

alter table teacher_subjects enable row level security;
alter table teacher_subjects force row level security;

create policy teacher_subjects_tenant_isolation on teacher_subjects
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

-- A link table: rows are removed for real when a teacher's subjects change.
grant select, insert, delete on teacher_subjects to pariksha_app;

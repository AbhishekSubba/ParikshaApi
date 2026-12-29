-- 0006 Profiles: extra columns that only students or only staff have.
-- student_profiles.target_exam_id and lead_id get their foreign keys in the module that creates
-- exams (Module 2) and leads (Module 6).

create table student_profiles (
    user_id             uuid            primary key references users (id),
    tenant_id           uuid            not null references tenants (id),
    city                text            null,
    state_code          char(2)         null,
    date_of_birth       date            null,
    guardian_name       text            null,
    guardian_phone      text            null,
    target_exam_id      uuid            null,
    target_year         smallint        null,
    level               text            null,
    admission_no        text            null,
    lead_id             uuid            null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null,

    constraint ck_student_profiles_state_code check (state_code is null or state_code ~ '^[0-9]{2}$'),
    constraint ck_student_profiles_level check (level is null or level in ('class-11', 'class-12', 'dropper', 'graduate')),
    constraint ck_student_profiles_target_year check (target_year is null or target_year between 2000 and 2100)
);

create unique index ux_student_profiles_admission_no on student_profiles (tenant_id, admission_no)
    where admission_no is not null and deleted_at is null;
create index ix_student_profiles_tenant_id on student_profiles (tenant_id);
create index ix_student_profiles_target_exam_id on student_profiles (target_exam_id) where target_exam_id is not null;
create index ix_student_profiles_lead_id on student_profiles (lead_id) where lead_id is not null;

create trigger trg_student_profiles_updated_at
    before update on student_profiles
    for each row execute function trg_set_updated_at();

alter table student_profiles enable row level security;
alter table student_profiles force row level security;

create policy student_profiles_tenant_isolation on student_profiles
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on student_profiles to pariksha_app;


create table staff_profiles (
    user_id             uuid            primary key references users (id),
    tenant_id           uuid            not null references tenants (id),
    area                text            null,
    designation         text            null,
    joined_on           date            null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null
);

create index ix_staff_profiles_tenant_id on staff_profiles (tenant_id);

create trigger trg_staff_profiles_updated_at
    before update on staff_profiles
    for each row execute function trg_set_updated_at();

alter table staff_profiles enable row level security;
alter table staff_profiles force row level security;

create policy staff_profiles_tenant_isolation on staff_profiles
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on staff_profiles to pariksha_app;

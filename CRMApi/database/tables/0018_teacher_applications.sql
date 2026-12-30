-- 0018 Teacher applications: people who apply to teach, with their degree as a document.
--
-- While an application waits, its person has the role Applicant, which opens nothing but their own application. An Admin or the SuperAdmin
-- decides. The document sits in a table of its own, so no list ever reads it by accident, and the application role can add and read
-- documents but never change one.

set app.platform = 'on';

alter table users drop constraint ck_users_role;
alter table users add constraint ck_users_role
    check (role in ('SuperAdmin', 'Admin', 'Teacher', 'Counsellor', 'Accounts', 'Student', 'Applicant', 'Guest'));

create table teacher_applications (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    user_id             uuid            not null references users (id),
    -- The highest degree, for example "M.Sc. Physics".
    qualification       text            not null,
    -- What the person says they teach. The Admin picks the real subjects when approving.
    subjects_text       text            not null,
    experience          text            not null default '',
    phone               text            null,
    status              text            not null default 'pending',
    decided_by          uuid            null references users (id),
    decided_at          timestamptz     null,
    -- Shown to the person when the application is rejected.
    decision_note       text            null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null,

    constraint ck_teacher_applications_status check (status in ('pending', 'approved', 'rejected')),
    constraint ck_teacher_applications_qualification check (length(btrim(qualification)) between 2 and 120),
    constraint ck_teacher_applications_subjects check (length(btrim(subjects_text)) between 2 and 200),
    constraint ck_teacher_applications_experience check (length(experience) <= 1000),
    constraint ck_teacher_applications_phone check (phone is null or phone ~ '^[6-9][0-9]{9}$'),
    constraint ck_teacher_applications_note check (decision_note is null or length(decision_note) <= 1000),
    constraint ck_teacher_applications_decided check ((status = 'pending') = (decided_at is null))
);

-- One application can wait at a time for each person.
create unique index ux_teacher_applications_pending on teacher_applications (user_id) where status = 'pending' and deleted_at is null;
create index ix_teacher_applications_list on teacher_applications (tenant_id, status, created_at desc) where deleted_at is null;
create index ix_teacher_applications_user on teacher_applications (user_id, created_at desc);
create index ix_teacher_applications_decided_by on teacher_applications (decided_by) where decided_by is not null;

create trigger trg_teacher_applications_updated_at
    before update on teacher_applications
    for each row execute function trg_set_updated_at();

alter table teacher_applications enable row level security;
alter table teacher_applications force row level security;

create policy teacher_applications_tenant_isolation on teacher_applications
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on teacher_applications to pariksha_app;

create table teacher_documents (
    application_id      uuid            primary key references teacher_applications (id),
    tenant_id           uuid            not null references tenants (id),
    file_name           text            not null,
    -- Worked out from the file's own first bytes, never taken from the browser.
    content_type        text            not null,
    content             bytea           not null,
    created_at          timestamptz     not null default now(),

    constraint ck_teacher_documents_name check (length(file_name) between 1 and 120),
    constraint ck_teacher_documents_type check (content_type in ('application/pdf', 'image/jpeg', 'image/png')),
    constraint ck_teacher_documents_size check (octet_length(content) between 1 and 5242880)
);

create index ix_teacher_documents_tenant_id on teacher_documents (tenant_id);

alter table teacher_documents enable row level security;
alter table teacher_documents force row level security;

create policy teacher_documents_tenant_isolation on teacher_documents
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

-- No update and no delete: what was handed in is what the Admin decided on.
grant select, insert on teacher_documents to pariksha_app;

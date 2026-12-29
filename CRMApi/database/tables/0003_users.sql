-- 0003 Users: everyone who can sign in. One Google account is one user on the whole platform,
-- which is what makes "one Gmail = one institute".

create table users (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            null references tenants (id),
    email               text            not null,
    email_key           text            not null,
    full_name           text            not null,
    phone               text            null,
    avatar_url          text            null,
    role                text            not null,
    status              text            not null default 'invited',
    google_subject      text            null,
    last_login_at       timestamptz     null,
    preferred_language  text            not null default 'en',
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null,

    constraint ck_users_role check (role in ('SuperAdmin', 'InstituteAdmin', 'Teacher', 'Counsellor', 'Accounts', 'Student')),
    constraint ck_users_status check (status in ('invited', 'active', 'disabled')),
    -- SuperAdmin belongs to the platform, everyone else belongs to exactly one institute.
    constraint ck_users_role_tenant check ((role = 'SuperAdmin') = (tenant_id is null)),
    constraint ck_users_email_key check (email_key = lower(email_key) and length(email_key) between 3 and 320),
    constraint ck_users_preferred_language check (preferred_language in ('en', 'hi'))
);

-- email is what we show. email_key is what we compare: lower case, and for Gmail the dots and
-- the +tag removed, because Google treats john.doe+x@gmail.com and johndoe@gmail.com as one mailbox.
create unique index ux_users_email_key on users (email_key) where deleted_at is null;
create unique index ux_users_google_subject on users (google_subject) where google_subject is not null and deleted_at is null;
create index ix_users_tenant_role_status on users (tenant_id, role, status) where deleted_at is null;

create trigger trg_users_updated_at
    before update on users
    for each row execute function trg_set_updated_at();

alter table users enable row level security;
alter table users force row level security;

create policy users_tenant_isolation on users
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

-- No DELETE: users are soft-deleted by setting deleted_at.
grant select, insert, update on users to pariksha_app;

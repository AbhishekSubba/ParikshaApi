-- 0009 Imports: an Excel or CSV sheet is uploaded, checked, and only then saved.
--
-- Step one stores the sheet in import_jobs.file_content and the problems in import_job_errors.
-- Step two (confirm) reads the sheet again, checks it again, and saves the good rows. The sheet is
-- removed from the row as soon as the job ends, so only the counts and the error report are kept.
-- A job is kept as history, so there is no deleted_at.

create table import_jobs (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    kind                text            not null,
    file_name           text            not null,
    sheet_name          text            not null,
    size_bytes          bigint          not null,
    file_content        bytea           null,
    status              text            not null default 'previewed',
    total_rows          integer         not null default 0,
    valid_rows          integer         not null default 0,
    error_rows          integer         not null default 0,
    duplicate_rows      integer         not null default 0,
    imported_rows       integer         null,
    -- True when the sheet had more problems than import_job_errors keeps.
    errors_truncated    boolean         not null default false,
    started_at          timestamptz     null,
    completed_at        timestamptz     null,
    created_by          uuid            null references users (id),
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    constraint ck_import_jobs_kind check (kind in ('questions', 'students', 'leads')),
    constraint ck_import_jobs_status check (status in ('previewed', 'processing', 'completed', 'failed', 'cancelled')),
    constraint ck_import_jobs_counts check (total_rows >= 0 and valid_rows >= 0 and error_rows >= 0 and duplicate_rows >= 0 and size_bytes >= 0)
);

create index ix_import_jobs_recent on import_jobs (tenant_id, kind, created_at desc);
create index ix_import_jobs_created_by on import_jobs (created_by) where created_by is not null;

create trigger trg_import_jobs_updated_at
    before update on import_jobs
    for each row execute function trg_set_updated_at();

alter table import_jobs enable row level security;
alter table import_jobs force row level security;

create policy import_jobs_tenant_isolation on import_jobs
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on import_jobs to pariksha_app;

-- One row per problem found in a sheet. Written once, never changed.
create table import_job_errors (
    id                  bigint          generated always as identity primary key,
    tenant_id           uuid            not null references tenants (id),
    job_id              uuid            not null references import_jobs (id),
    row_number          integer         not null,
    column_name         text            not null,
    message             text            not null,
    fix                 text            not null default '',
    created_at          timestamptz     not null default now()
);

create index ix_import_job_errors_job on import_job_errors (job_id, row_number, id);
create index ix_import_job_errors_tenant_id on import_job_errors (tenant_id);

alter table import_job_errors enable row level security;
alter table import_job_errors force row level security;

create policy import_job_errors_tenant_isolation on import_job_errors
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert on import_job_errors to pariksha_app;

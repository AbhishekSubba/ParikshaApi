-- 0016 Audit log (Module 8).
--
-- One row for each thing a member of staff (or the platform owner) CHANGED: a student added, a test published, a payment refunded,
-- a key corrected. It also records the reads that matter for privacy: a downloaded export and a revealed phone number.
-- The API writes a row after the action succeeded. It stores who, what, which record, when and from where. It never stores a request
-- body, an answer to a question, a token or a secret.
--
-- The log is append-only, so the usual updated_at and deleted_at columns do not apply: the application role may read and add rows,
-- never change them. Only the cleanup job (the platform scope) may delete rows, and only old ones.
-- tenant_id is null for what the platform owner does outside any institute (creating an institute, for example).

set app.platform = 'on';

create table audit_logs (
    id              uuid            primary key default gen_random_uuid(),
    tenant_id       uuid            null references tenants (id),
    actor_id        uuid            null references users (id),
    -- The name and role at the time, so the log still reads right after a person is renamed or removed.
    actor_name      text            not null,
    actor_role      text            not null,
    -- "controller.action" in lower case with dashes: "admin-staff.create".
    action          text            not null,
    -- What the action worked on: the controller's name ("admin-staff") and the record's id from the address, when there is one.
    entity_type     text            null,
    entity_id       uuid            null,
    method          text            not null,
    -- The route as written in the code ("api/v1/admin/staff/{id}"), never the real address, so no query string or search text is kept.
    path            text            not null,
    status_code     smallint        not null,
    ip              text            null,
    user_agent      text            null,
    created_at      timestamptz     not null default now(),

    constraint ck_audit_logs_action check (length(action) between 1 and 120),
    constraint ck_audit_logs_method check (method in ('GET', 'POST', 'PUT', 'PATCH', 'DELETE')),
    constraint ck_audit_logs_status check (status_code between 100 and 599)
);

-- The screen: newest first, for one institute.
create index ix_audit_logs_list on audit_logs (tenant_id, created_at desc, id desc);
create index ix_audit_logs_actor on audit_logs (actor_id, created_at desc) where actor_id is not null;
create index ix_audit_logs_entity on audit_logs (tenant_id, entity_type, entity_id) where entity_id is not null;
-- The cleanup job looks at the oldest rows of every institute.
create index ix_audit_logs_age on audit_logs (created_at);

alter table audit_logs enable row level security;
alter table audit_logs force row level security;

-- Read and add rows in your own institute (the platform owner sees every row). Delete only as the platform. No update at all.
create policy audit_logs_select on audit_logs for select
    using (app_is_platform() or tenant_id = (select app_tenant_id()));

create policy audit_logs_insert on audit_logs for insert
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

create policy audit_logs_delete on audit_logs for delete
    using (app_is_platform());

grant select, insert, delete on audit_logs to pariksha_app;

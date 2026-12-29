-- 0015 WhatsApp messaging (Module 7).
--
-- Templates are the texts an institute is allowed to send, each approved by WhatsApp. A campaign sends one template
-- to a group of students at a chosen time. Every message to every person is a row in whatsapp_messages, which is also
-- the queue the background worker reads. Replies from families are kept in whatsapp_replies.
--
-- A message is sent only to a person who agreed to WhatsApp messages (leads.whatsapp_opt_in, student_profiles.whatsapp_reminders).
-- A family that answers STOP is switched off by whatsapp_reply_apply.

set app.platform = 'on';

create table whatsapp_templates (
    id                      uuid            primary key default gen_random_uuid(),
    tenant_id               uuid            not null references tenants (id),
    name                    text            not null,
    -- Variables are written in square brackets: "Hello [Student name]".
    body                    text            not null,
    variables               text[]          not null default '{}',
    status                  text            not null default 'in-review',
    -- A job the application itself does. "fee-reminder" is the text the Fees screen sends. At most one template has each purpose.
    purpose                 text            null,
    suggested_audience      text            null,
    used_count              integer         not null default 0,
    -- WhatsApp's own id for the template, once it has been sent for approval.
    provider_template_id    text            null,
    submitted_on            date            null,
    submitted_at            timestamptz     null,
    reviewed_at             timestamptz     null,
    rejection_reason        text            null,
    created_by              uuid            null references users (id),
    created_at              timestamptz     not null default now(),
    updated_at              timestamptz     not null default now(),
    deleted_at              timestamptz     null,

    constraint ck_wa_templates_name check (length(btrim(name)) between 3 and 60),
    constraint ck_wa_templates_body check (length(btrim(body)) between 20 and 600),
    constraint ck_wa_templates_status check (status in ('approved', 'in-review', 'rejected')),
    constraint ck_wa_templates_purpose check (purpose is null or purpose in ('fee-reminder')),
    constraint ck_wa_templates_audience check (suggested_audience is null or suggested_audience in ('overdue-fees', 'all-students')),
    constraint ck_wa_templates_used check (used_count >= 0),
    -- A template that was turned down says why.
    constraint ck_wa_templates_rejection check (status <> 'rejected' or rejection_reason is not null)
);

create unique index ux_wa_templates_name on whatsapp_templates (tenant_id, lower(name)) where deleted_at is null;
create unique index ux_wa_templates_purpose on whatsapp_templates (tenant_id, purpose) where purpose is not null and deleted_at is null;
-- The review job looks at the templates that wait for WhatsApp.
create index ix_wa_templates_review on whatsapp_templates (submitted_at) where status = 'in-review' and deleted_at is null;
create index ix_wa_templates_created_by on whatsapp_templates (created_by) where created_by is not null;

create trigger trg_wa_templates_updated_at
    before update on whatsapp_templates
    for each row execute function trg_set_updated_at();

alter table whatsapp_templates enable row level security;
alter table whatsapp_templates force row level security;

create policy whatsapp_templates_tenant_isolation on whatsapp_templates
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on whatsapp_templates to pariksha_app;


create table whatsapp_campaigns (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    name                text            not null,
    template_id         uuid            not null references whatsapp_templates (id),
    -- What the template was called when the campaign was made, so the list still reads right if it is renamed.
    template_name       text            not null,
    -- "overdue-fees", "all-students" or "batch:<batch id>".
    audience_key        text            not null,
    audience_name       text            null,
    -- draft: kept, not sent. scheduled: goes out at scheduled_at. sending: the messages are being sent. sent: all done.
    status              text            not null default 'draft',
    scheduled_at        timestamptz     not null default now(),
    -- How many people it goes to. An estimate until the campaign starts, then the number of messages queued.
    recipients          integer         not null default 0,
    started_at          timestamptz     null,
    completed_at        timestamptz     null,
    created_by          uuid            null references users (id),
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null,

    constraint ck_wa_campaigns_name check (length(btrim(name)) between 3 and 80),
    constraint ck_wa_campaigns_status check (status in ('draft', 'scheduled', 'sending', 'sent', 'cancelled')),
    constraint ck_wa_campaigns_audience check (audience_key ~ '^(overdue-fees|all-students|batch:[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})$'),
    constraint ck_wa_campaigns_recipients check (recipients >= 0)
);

create index ix_wa_campaigns_list on whatsapp_campaigns (tenant_id, scheduled_at desc) where deleted_at is null;
-- The worker looks for campaigns whose time has come.
create index ix_wa_campaigns_due on whatsapp_campaigns (scheduled_at) where status = 'scheduled' and deleted_at is null;
create index ix_wa_campaigns_template on whatsapp_campaigns (template_id);
create index ix_wa_campaigns_created_by on whatsapp_campaigns (created_by) where created_by is not null;

create trigger trg_wa_campaigns_updated_at
    before update on whatsapp_campaigns
    for each row execute function trg_set_updated_at();

alter table whatsapp_campaigns enable row level security;
alter table whatsapp_campaigns force row level security;

create policy whatsapp_campaigns_tenant_isolation on whatsapp_campaigns
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on whatsapp_campaigns to pariksha_app;


-- One row for each message to one person. It is the queue too: the worker takes queued rows with
-- "for update skip locked", so two workers never send the same message.
create table whatsapp_messages (
    id                      uuid            primary key default gen_random_uuid(),
    tenant_id               uuid            not null references tenants (id),
    -- campaign: part of a campaign. lead: one message from the lead's page. fee-reminder: from the Fees screen.
    kind                    text            not null,
    campaign_id             uuid            null references whatsapp_campaigns (id),
    template_id             uuid            not null references whatsapp_templates (id),
    lead_id                 uuid            null references leads (id),
    student_id              uuid            null references users (id),
    -- Ten digits. A skipped row may have none.
    to_phone                text            null,
    -- The text with the person's details filled in, as it is shown on the lead's timeline.
    body                    text            not null,
    -- The values of the variables, for a provider that sends a template with values and not a text.
    variables               jsonb           not null default '{}'::jsonb,
    -- queued: waits for the worker. sending: the worker has it. sent: WhatsApp took it. delivered, read: WhatsApp told us.
    -- failed: gave up. skipped: never queued (a detail the template needs is missing).
    status                  text            not null default 'queued',
    attempts                smallint        not null default 0,
    next_attempt_at         timestamptz     not null default now(),
    locked_at               timestamptz     null,
    locked_by               text            null,
    provider_message_id     text            null,
    error                   text            null,
    sent_at                 timestamptz     null,
    delivered_at            timestamptz     null,
    read_at                 timestamptz     null,
    replied_at              timestamptz     null,
    created_by              uuid            null references users (id),
    created_at              timestamptz     not null default now(),
    updated_at              timestamptz     not null default now(),

    constraint ck_wa_messages_kind check (kind in ('campaign', 'lead', 'fee-reminder')),
    constraint ck_wa_messages_status check (status in ('queued', 'sending', 'sent', 'delivered', 'read', 'failed', 'skipped')),
    constraint ck_wa_messages_phone check (status = 'skipped' or to_phone ~ '^[6-9][0-9]{9}$'),
    constraint ck_wa_messages_campaign check ((kind = 'campaign') = (campaign_id is not null)),
    constraint ck_wa_messages_body check (length(body) <= 1600),
    constraint ck_wa_messages_attempts check (attempts >= 0)
);

-- The queue: only the rows that wait.
create index ix_wa_messages_queue on whatsapp_messages (next_attempt_at, id) where status = 'queued';
-- A worker that died leaves rows in "sending"; they are found by their lock time.
create index ix_wa_messages_stale on whatsapp_messages (locked_at) where status = 'sending';
create index ix_wa_messages_campaign on whatsapp_messages (campaign_id, status) where campaign_id is not null;
create index ix_wa_messages_lead on whatsapp_messages (lead_id, created_at desc) where lead_id is not null;
create index ix_wa_messages_student on whatsapp_messages (student_id, created_at desc) where student_id is not null;
create index ix_wa_messages_template on whatsapp_messages (template_id);
create index ix_wa_messages_created_by on whatsapp_messages (created_by) where created_by is not null;
-- A reply is matched to the last message sent to that number.
create index ix_wa_messages_phone on whatsapp_messages (tenant_id, to_phone, sent_at desc) where sent_at is not null;
-- WhatsApp's status reports name the message by its own id.
create unique index ux_wa_messages_provider on whatsapp_messages (tenant_id, provider_message_id) where provider_message_id is not null;

create trigger trg_wa_messages_updated_at
    before update on whatsapp_messages
    for each row execute function trg_set_updated_at();

alter table whatsapp_messages enable row level security;
alter table whatsapp_messages force row level security;

create policy whatsapp_messages_tenant_isolation on whatsapp_messages
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on whatsapp_messages to pariksha_app;


-- What families wrote back. Written once, never changed.
create table whatsapp_replies (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    -- WhatsApp's id for this reply, so the same report twice is stored once.
    provider_event_id   text            null,
    from_phone          text            not null,
    body                text            not null,
    received_at         timestamptz     not null,
    -- The message it answers, when we could tell.
    message_id          uuid            null references whatsapp_messages (id),
    lead_id             uuid            null references leads (id),
    student_id          uuid            null references users (id),
    -- True when the reply was STOP and the family was switched off.
    opted_out           boolean         not null default false,
    created_at          timestamptz     not null default now(),

    constraint ck_wa_replies_phone check (from_phone ~ '^[6-9][0-9]{9}$'),
    constraint ck_wa_replies_body check (length(body) <= 1000)
);

create unique index ux_wa_replies_event on whatsapp_replies (tenant_id, provider_event_id) where provider_event_id is not null;
create index ix_wa_replies_phone on whatsapp_replies (tenant_id, from_phone, received_at desc);
create index ix_wa_replies_message on whatsapp_replies (message_id) where message_id is not null;
create index ix_wa_replies_lead on whatsapp_replies (lead_id) where lead_id is not null;
create index ix_wa_replies_student on whatsapp_replies (student_id) where student_id is not null;

alter table whatsapp_replies enable row level security;
alter table whatsapp_replies force row level security;

create policy whatsapp_replies_tenant_isolation on whatsapp_replies
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert on whatsapp_replies to pariksha_app;

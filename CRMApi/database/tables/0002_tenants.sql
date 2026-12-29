-- 0002 Tenants: one row per institute. This is the tenant itself, so it has no tenant_id and no
-- row-level security. Routines filter on it directly.

create table tenants (
    id                  uuid            primary key default gen_random_uuid(),
    slug                text            not null,
    name                text            not null,
    legal_name          text            not null,
    status              text            not null default 'trial',
    plan                text            not null default 'starter',
    logo_url            text            null,
    primary_color       text            null,
    contact_email       text            not null,
    contact_phone       text            null,
    address_line1       text            not null,
    address_line2       text            null,
    city                text            not null,
    state_code          char(2)         not null,
    pincode             text            not null,
    gst_registered      boolean         not null default false,
    gstin               text            null,
    sac_code            text            not null default '999293',
    gst_rate            numeric(5,2)    not null default 18,
    timezone            text            not null default 'Asia/Kolkata',
    default_language    text            not null default 'en',
    trial_ends_at       timestamptz     null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null,

    constraint ck_tenants_slug check (slug ~ '^[a-z0-9][a-z0-9-]{1,38}[a-z0-9]$'),
    constraint ck_tenants_status check (status in ('trial', 'active', 'suspended')),
    constraint ck_tenants_plan check (length(plan) between 1 and 40),
    constraint ck_tenants_primary_color check (primary_color is null or primary_color ~ '^#[0-9A-Fa-f]{6}$'),
    constraint ck_tenants_state_code check (state_code ~ '^[0-9]{2}$'),
    constraint ck_tenants_pincode check (pincode ~ '^[0-9]{6}$'),
    constraint ck_tenants_gst_rate check (gst_rate >= 0 and gst_rate <= 100),
    constraint ck_tenants_gstin_required check (not gst_registered or gstin is not null),
    constraint ck_tenants_gstin_format check (gstin is null or gstin ~ '^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$'),
    constraint ck_tenants_default_language check (default_language in ('en', 'hi'))
);

create unique index ux_tenants_slug on tenants (slug) where deleted_at is null;
create index ix_tenants_status on tenants (status) where deleted_at is null;

create trigger trg_tenants_updated_at
    before update on tenants
    for each row execute function trg_set_updated_at();

grant select, insert, update on tenants to pariksha_app;

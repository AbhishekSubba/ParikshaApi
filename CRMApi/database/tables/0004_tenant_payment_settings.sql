-- 0004 Tenant payment settings: each institute's own Razorpay keys, encrypted by the API with AES-GCM.
-- Module 6 writes and reads this table. It is created now because it belongs to the tenant.

create table tenant_payment_settings (
    tenant_id                   uuid            primary key references tenants (id),
    razorpay_key_id             text            not null,
    razorpay_key_secret_enc     bytea           not null,
    razorpay_webhook_secret_enc bytea           not null,
    key_version                 int             not null default 1,
    is_live                     boolean         not null default false,
    enabled                     boolean         not null default false,
    updated_by                  uuid            null references users (id),
    created_at                  timestamptz     not null default now(),
    updated_at                  timestamptz     not null default now(),
    deleted_at                  timestamptz     null
);

create index ix_tenant_payment_settings_updated_by on tenant_payment_settings (updated_by) where updated_by is not null;

create trigger trg_tenant_payment_settings_updated_at
    before update on tenant_payment_settings
    for each row execute function trg_set_updated_at();

alter table tenant_payment_settings enable row level security;
alter table tenant_payment_settings force row level security;

create policy tenant_payment_settings_tenant_isolation on tenant_payment_settings
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on tenant_payment_settings to pariksha_app;

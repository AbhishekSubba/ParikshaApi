-- 0005 Refresh tokens: only the SHA-256 of a token is stored, never the token. Rows are never
-- deleted by the API. A token that is used is marked revoked and points to its replacement.
-- Presenting a token that was already used revokes its whole family.

create table refresh_tokens (
    id                  uuid            primary key,
    user_id             uuid            not null references users (id),
    tenant_id           uuid            null references tenants (id),
    token_hash          bytea           not null,
    family_id           uuid            not null,
    issued_at           timestamptz     not null default now(),
    expires_at          timestamptz     not null,
    revoked_at          timestamptz     null,
    revoked_reason      text            null,
    replaced_by_id      uuid            null references refresh_tokens (id),
    created_ip          inet            null,
    user_agent          text            null,

    constraint ck_refresh_tokens_hash check (length(token_hash) = 32),
    constraint ck_refresh_tokens_reason check (revoked_reason is null or revoked_reason in ('rotated', 'logout', 'reuse_detected', 'account_removed', 'account_disabled'))
);

create unique index ux_refresh_tokens_token_hash on refresh_tokens (token_hash);
create index ix_refresh_tokens_user_id on refresh_tokens (user_id);
create index ix_refresh_tokens_family_id on refresh_tokens (family_id);
create index ix_refresh_tokens_replaced_by_id on refresh_tokens (replaced_by_id) where replaced_by_id is not null;
create index ix_refresh_tokens_tenant_id on refresh_tokens (tenant_id) where tenant_id is not null;
create index ix_refresh_tokens_expires_at on refresh_tokens (expires_at);

alter table refresh_tokens enable row level security;
alter table refresh_tokens force row level security;

-- Sign-in and refresh run before the tenant is known, so they are platform calls.
create policy refresh_tokens_tenant_isolation on refresh_tokens
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on refresh_tokens to pariksha_app;

-- 0020 The institute model goes away: the app is one platform, so no row needs to say whose it is.
--
-- On an existing database: stop the API, take a backup, run ONLY this file (as pariksha_migrator), then 03_routines.sql, then start the
-- new API. The old API does not work after this file, and there is no way back except the backup.
-- It keeps every row. It is one transaction, so it stops and changes nothing when the database holds more than one institute, a row of
-- another one, or an institute that is suspended or deleted, and at any other error.
--
-- What it removes
--   tenants                   becomes platform_profile: the one row with the name, address, tax and contact details that receipts need.
--                             Its columns status, plan, trial_ends_at and deleted_at go.
--   tenant_payment_settings   becomes payment_settings (the Razorpay keys), without tenant_id.
--   tenant_id                 goes from every other table, with its foreign keys and indexes. A longer index or unique rule is made
--                             again without it.
--   Row-level security        goes from every table but audit_logs. It only kept institutes apart. audit_logs keeps the rule that only a
--                             platform call may delete from it.
--   app_tenant_id()           and the routines that looked an institute up.

begin;

set app.platform = 'on';

do $$
declare
    v_home uuid;
    v_found bigint;
    r record;
begin
    if (select count(*) from tenants) > 1 then
        raise exception 'This database holds % rows in tenants. Keep one, and move or remove the data of the others, then run this file again.', (select count(*) from tenants);
    end if;
    if exists (select 1 from tenants where deleted_at is not null) then
        raise exception 'The one institute of this database is marked as deleted. Clear its deleted_at, then run this file again.';
    end if;
    if exists (select 1 from tenants where status = 'suspended') then
        raise exception 'The one institute of this database is suspended, and a platform cannot be. Change its status, then run this file again.';
    end if;
    select id into v_home from tenants;

    select count(*) into v_found from audit_logs where tenant_id is null;
    if v_found > 0 then
        raise notice '% old rows of the audit log belong to no institute. Until now only a SuperAdmin saw them. From now on every Admin does.', v_found;
    end if;

    -- The foreign keys promise this. It is checked again because there is no way to tell afterwards.
    for r in
        select c.table_name from information_schema.columns c
        join information_schema.tables t on t.table_schema = c.table_schema and t.table_name = c.table_name and t.table_type = 'BASE TABLE'
        where c.table_schema = 'public' and c.column_name = 'tenant_id'
        order by c.table_name
    loop
        execute format('select count(*) from %I where tenant_id is distinct from $1 and tenant_id is not null', r.table_name) into v_found using v_home;
        if v_found > 0 then
            raise exception '% rows of % belong to another institute. Nothing was changed.', v_found, r.table_name;
        end if;
    end loop;
end
$$;

-- ------------------------------------------------------------ Row-level security
do $$
declare
    r record;
begin
    for r in select p.tablename, p.policyname from pg_policies p where p.schemaname = 'public' loop
        execute format('drop policy %I on %I', r.policyname, r.tablename);
    end loop;

    for r in
        select c.relname from pg_class c
        where c.relnamespace = 'public'::regnamespace and c.relkind = 'r' and c.relrowsecurity and c.relname <> 'audit_logs'
    loop
        execute format('alter table %I no force row level security', r.relname);
        execute format('alter table %I disable row level security', r.relname);
    end loop;
end
$$;

create policy audit_logs_select on audit_logs for select using (true);
create policy audit_logs_insert on audit_logs for insert with check (true);
create policy audit_logs_delete on audit_logs for delete using (app_is_platform());

-- ------------------------------------------------------------ tenant_id
alter table users drop constraint ck_users_role_tenant;

do $$
declare
    v_again text[] := array[]::text[];
    v_statement text;
    r record;
begin
    -- Unique rules and keys that start with tenant_id, but not the key of tenant_payment_settings, which is tenant_id alone.
    for r in
        select c.conrelid::regclass as tbl, c.conname, pg_get_constraintdef(c.oid) as def
        from pg_constraint c
        where c.connamespace = 'public'::regnamespace and c.contype in ('p', 'u') and pg_get_constraintdef(c.oid) like '%(tenant_id, %'
    loop
        v_again := v_again || format('alter table %s add constraint %I %s', r.tbl, r.conname, replace(r.def, '(tenant_id, ', '('));
    end loop;

    -- Indexes on tenant_id and something else. An index on tenant_id alone has no use any more.
    for r in
        select i.indexdef
        from pg_indexes i
        where i.schemaname = 'public'
          and i.indexdef like '%(tenant_id, %'
          and not exists (select 1 from pg_constraint c where c.connamespace = 'public'::regnamespace and c.conname = i.indexname)
    loop
        v_again := v_again || replace(r.indexdef, '(tenant_id, ', '(');
    end loop;

    -- Dropping the column drops its foreign key and every index and rule that uses it.
    for r in
        select c.table_name from information_schema.columns c
        join information_schema.tables t on t.table_schema = c.table_schema and t.table_name = c.table_name and t.table_type = 'BASE TABLE'
        where c.table_schema = 'public' and c.column_name = 'tenant_id'
    loop
        execute format('alter table %I drop column tenant_id', r.table_name);
    end loop;

    foreach v_statement in array v_again loop
        execute v_statement;
    end loop;
end
$$;

alter index ix_users_tenant_role_status rename to ix_users_role_status;
alter index ix_series_subscriptions_tenant_id rename to ix_series_subscriptions_created_at;
alter index ix_question_key_corrections_tenant_id rename to ix_question_key_corrections_created_at;
alter index ix_razorpay_events_tenant rename to ix_razorpay_events_received_at;

-- ------------------------------------------------------------ The two tables that were about the institute itself
alter table tenant_payment_settings rename to payment_settings;
alter index ix_tenant_payment_settings_updated_by rename to ix_payment_settings_updated_by;
alter table payment_settings rename constraint tenant_payment_settings_updated_by_fkey to payment_settings_updated_by_fkey;
alter trigger trg_tenant_payment_settings_updated_at on payment_settings rename to trg_payment_settings_updated_at;
-- One row at most, as the old key promised.
create unique index ux_payment_settings_one_row on payment_settings ((true));

alter table tenants rename to platform_profile;
alter table platform_profile
    drop column status,
    drop column plan,
    drop column trial_ends_at,
    drop column deleted_at;
alter trigger trg_tenants_updated_at on platform_profile rename to trg_platform_profile_updated_at;
create unique index ux_platform_profile_one_row on platform_profile ((true));

do $$
declare
    r record;
begin
    for r in select conname from pg_constraint where conrelid = 'platform_profile'::regclass and conname like '%tenants%' loop
        execute format('alter table platform_profile rename constraint %I to %I', r.conname, replace(r.conname, 'tenants', 'platform_profile'));
    end loop;
end
$$;

-- ------------------------------------------------------------ Routines that are not made again by 03_routines.sql
do $$
begin
    perform app_drop_routine('fn_tenants_get');
    perform app_drop_routine('fn_tenants_get_by_slug');
    perform app_drop_routine('fn_tenants_update_profile');
    perform app_drop_routine('app_tenant_id');
end
$$;

commit;

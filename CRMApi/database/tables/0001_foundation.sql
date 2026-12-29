-- 0001 Foundation: helpers shared by every table and routine.
-- Runs once, as the migrator role.

-- Keeps updated_at current. Attach with: create trigger ... before update ... execute function trg_set_updated_at();
create or replace function trg_set_updated_at()
returns trigger
language plpgsql
as $$
begin
    new.updated_at := now();
    return new;
end;
$$;

-- The tenant the API says this transaction works for. The API sets it with
-- set_config('app.tenant_id', '<guid>', true). After the transaction ends PostgreSQL may leave an
-- empty string behind, so the empty string is read as "not set".
create or replace function app_tenant_id()
returns uuid
language sql
stable
as $$
    select nullif(current_setting('app.tenant_id', true), '')::uuid
$$;

-- True when the API runs a platform call (sign-in, token refresh, SuperAdmin work, background jobs).
create or replace function app_is_platform()
returns boolean
language sql
stable
as $$
    select coalesce(current_setting('app.platform', true), '') = 'on'
$$;

-- Drops every overload of a routine by name. Each routine script starts with this, so a changed
-- signature never leaves an old overload behind.
create or replace function app_drop_routine(p_name text)
returns void
language plpgsql
as $$
declare
    r record;
begin
    for r in
        select p.oid::regprocedure as signature, p.prokind
        from pg_proc p
        where p.proname = p_name
          and p.pronamespace = 'public'::regnamespace
    loop
        execute format('drop %s %s', case r.prokind when 'p' then 'procedure' else 'function' end, r.signature);
    end loop;
end;
$$;

grant usage on schema public to pariksha_app;

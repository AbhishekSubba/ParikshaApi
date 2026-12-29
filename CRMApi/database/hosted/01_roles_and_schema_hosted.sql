-- Pariksha, step 1 of 3, for a HOSTED PostgreSQL such as Azure Database for PostgreSQL Flexible Server.
--
-- A hosted server does not give you a superuser. You sign in as the server's admin login (the one you chose when you made the
-- server). It can create logins and databases, but it is not a superuser. This file does what ../01_roles_and_schema.sql does,
-- with one difference: it first makes the admin login a member of the two roles it creates, so the admin is allowed to hand the
-- database over to them. Nothing else in the database scripts needs more than that.
--
-- Run it ONCE, as the admin login, connected to the pariksha database. The admin login must own that database, which is the case when
-- the admin made it (az postgres flexible-server db create, or CREATE DATABASE pariksha; run by the admin).
--
-- BEFORE YOU RUN IT: replace the two CHANGE_ME passwords below with passwords of your own. Use letters and digits only, they go into a
-- connection string. The file refuses to run while CHANGE_ME is left in. Keep the pariksha_app password for the API.
-- Do not commit the file with real passwords in it.
--
-- Then run 02_tables.sql and 03_routines.sql (in the folder above) signed in as pariksha_migrator.
--
-- Running it again is safe: logins that already exist keep their passwords, and the other steps repeat harmlessly.
-- The whole file is one transaction: if a step fails, nothing is changed.

do $$
declare
    v_migrator_password constant text := 'CHANGE_ME';
    v_app_password      constant text := 'CHANGE_ME';
    -- Written in two pieces on purpose, so that replacing every CHANGE_ME in this file does not change what the check looks for.
    v_placeholder       constant text := 'CHANGE' || '_ME';
begin
    if not exists (select 1 from pg_roles where rolname = 'pariksha_migrator') then
        if v_migrator_password = v_placeholder then
            raise exception 'Replace CHANGE_ME with a password for pariksha_migrator at the top of 01_roles_and_schema_hosted.sql, then run it again.';
        end if;
        execute format('create role pariksha_migrator login password %L', v_migrator_password);
    end if;

    if not exists (select 1 from pg_roles where rolname = 'pariksha_app') then
        if v_app_password = v_placeholder then
            raise exception 'Replace CHANGE_ME with a password for pariksha_app at the top of 01_roles_and_schema_hosted.sql, then run it again.';
        end if;
        execute format('create role pariksha_app login password %L', v_app_password);
    end if;

    -- The difference from the self-hosted file. Without membership, a login that is not a superuser cannot give a database to a role,
    -- cannot create a schema owned by a role, and cannot SET ROLE to it.
    execute format('grant pariksha_migrator to %I', current_user);
    execute format('grant pariksha_app to %I', current_user);
end
$$;

-- Hangfire (the background jobs) keeps its own tables here and creates them itself the first time the API starts.
-- Made now, while the admin login still owns the database.
create schema if not exists hangfire authorization pariksha_app;

do $$
begin
    execute format('alter database %I owner to pariksha_migrator', current_database());
end
$$;

-- The public schema holds the tables. Its owner changes together with the database owner on PostgreSQL 15 and newer, so this
-- is normally already true. The steps are tolerant: if the host owns the schema itself, they warn and the fallback below applies.
set role pariksha_migrator;

do $$
begin
    alter schema public owner to pariksha_migrator;
    revoke all on schema public from public;
    grant usage on schema public to pariksha_app;
exception
    when insufficient_privilege then
        raise warning 'Could not take over the public schema (the host owns it). The fallback grant that follows lets pariksha_migrator create the tables, but check that pariksha_app has USAGE on schema public.';
end
$$;

reset role;

do $$
begin
    grant usage, create on schema public to pariksha_migrator;
    grant usage on schema public to pariksha_app;
exception
    when insufficient_privilege then
        raise warning 'The fallback grants on schema public were not allowed either. Ask the host who owns schema public (select nspowner::regrole from pg_namespace where nspname = ''public'').';
end
$$;

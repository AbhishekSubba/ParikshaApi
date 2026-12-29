-- Pariksha, step 1 of 3: the two database logins and the schemas.
--
-- Run it ONCE, as a superuser (for example postgres), connected to the database you made for Pariksha:
--     create database pariksha;          -- run this first, from the "postgres" database
-- Then open a query window ON the pariksha database and run this file.
--
-- BEFORE YOU RUN IT: replace the two CHANGE_ME passwords below with passwords of your own and keep them for the API's
-- connection string (Database__ConnectionString, see database/README.md). The file refuses to run while CHANGE_ME is left in.
-- Do not commit the file with real passwords in it.
--
-- pariksha_migrator  owns the tables and functions. Only you use it, to run steps 2 and 3.
-- pariksha_app       what the API and Hangfire connect as. It can select, insert and update, but it cannot delete rows of
--                    the business tables or change the schema, and row-level security keeps each institute's rows apart.
--
-- Running it again is safe: logins that already exist are left as they are.

do $$
declare
    v_migrator_password constant text := 'CHANGE_ME';
    v_app_password      constant text := 'CHANGE_ME';
    -- Written in two pieces on purpose, so that replacing every CHANGE_ME in this file does not change what the check looks for.
    v_placeholder       constant text := 'CHANGE' || '_ME';
begin
    if not exists (select 1 from pg_roles where rolname = 'pariksha_migrator') then
        if v_migrator_password = v_placeholder then
            raise exception 'Replace CHANGE_ME with a password for pariksha_migrator at the top of database/01_roles_and_schema.sql, then run it again.';
        end if;
        execute format('create role pariksha_migrator login password %L', v_migrator_password);
    end if;

    if not exists (select 1 from pg_roles where rolname = 'pariksha_app') then
        if v_app_password = v_placeholder then
            raise exception 'Replace CHANGE_ME with a password for pariksha_app at the top of database/01_roles_and_schema.sql, then run it again.';
        end if;
        execute format('create role pariksha_app login password %L', v_app_password);
    end if;

    execute format('alter database %I owner to pariksha_migrator', current_database());
end
$$;

alter schema public owner to pariksha_migrator;
revoke all on schema public from public;
grant usage on schema public to pariksha_app;

-- Hangfire (the background jobs) keeps its own tables here and creates them itself the first time the API starts.
create schema if not exists hangfire authorization pariksha_app;

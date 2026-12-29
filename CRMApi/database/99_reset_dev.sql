-- DEVELOPMENT ONLY. Deletes every table, function, procedure and row of Pariksha, and the Hangfire tables, so you can run
-- 02_tables.sql and 03_routines.sql on an empty database again. The two logins are kept.
--
-- Run it as a superuser, connected to the Pariksha database. It refuses to run until you change 'NO' below to
-- 'YES-DELETE-EVERYTHING'. Never run it on a database that holds real data.

do $$
declare
    v_confirm constant text := 'NO';
begin
    if v_confirm <> 'YES-DELETE-EVERYTHING' then
        raise exception 'Nothing was deleted. To delete everything in database %, change ''NO'' to ''YES-DELETE-EVERYTHING'' at the top of database/99_reset_dev.sql.', current_database();
    end if;
end
$$;

drop schema if exists hangfire cascade;
drop schema public cascade;

create schema public authorization pariksha_migrator;
revoke all on schema public from public;
grant usage on schema public to pariksha_app;
create schema hangfire authorization pariksha_app;

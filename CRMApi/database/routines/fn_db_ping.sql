-- Answers 1. The readiness check of the API calls it to learn that the database can be reached and can run a routine.
select app_drop_routine('fn_db_ping');

create function fn_db_ping()
returns integer
language sql
immutable
as $$
    select 1
$$;

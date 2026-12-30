-- How many previous-year papers one browser may take before it has to sign in. The one place this number is written.
select app_drop_routine('fn_guest_paper_limit');

create function fn_guest_paper_limit()
returns integer
language sql
immutable
as $$
    select 5
$$;

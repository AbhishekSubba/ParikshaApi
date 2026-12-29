-- The status a test has right now. A scheduled test whose time has come is live, and one past its
-- close is closed, even before the job has saved that. Depends on no table, so it can be used anywhere.
select app_drop_routine('fn_test_effective_status');

create function fn_test_effective_status(p_status text, p_opens_at timestamptz, p_closes_at timestamptz)
returns text
language sql
stable
as $$
    select case
        when p_status in ('scheduled', 'live') and p_closes_at is not null and p_closes_at <= now() then 'closed'
        when p_status = 'scheduled' and p_opens_at is not null and p_opens_at <= now() then 'live'
        else p_status
    end
$$;

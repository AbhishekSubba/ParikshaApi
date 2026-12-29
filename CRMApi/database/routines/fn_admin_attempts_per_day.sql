-- How many attempts were started on each of the last p_days days (India time), today last, with zeros for quiet days.
select app_drop_routine('fn_admin_attempts_per_day');

create function fn_admin_attempts_per_day(p_tenant_id uuid, p_days integer, p_now timestamptz)
returns table (day date, attempts integer)
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_today date := (p_now at time zone 'Asia/Kolkata')::date;
    v_first date := (p_now at time zone 'Asia/Kolkata')::date - (greatest(p_days, 1) - 1);
begin
    return query
    select g.d::date,
           coalesce(c.n, 0)
    from generate_series(v_first, v_today, interval '1 day') as g(d)
    left join (select (a.started_at at time zone 'Asia/Kolkata')::date as started_on,
                      count(*)::integer as n
               from attempts a
               where a.tenant_id = p_tenant_id
                 and a.started_at >= (v_first::timestamp at time zone 'Asia/Kolkata')
               group by 1) c on c.started_on = g.d::date
    order by g.d;
end;
$$;

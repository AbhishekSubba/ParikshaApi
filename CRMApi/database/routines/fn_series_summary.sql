-- The three numbers above the admin series list. "This year" is the calendar year in India.
select app_drop_routine('fn_series_summary');

create function fn_series_summary()
returns table (series_count integer, enrolments integer, earned_this_year numeric)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select (select count(*)::integer from test_series s where s.deleted_at is null),
           (select count(*)::integer from series_subscriptions u where u.status = 'active' and u.valid_until > now()),
           coalesce((select sum(u.amount_paid)
                     from series_subscriptions u
                     where u.source = 'purchase'
                       and u.created_at >= (date_trunc('year', now() at time zone 'Asia/Kolkata') at time zone 'Asia/Kolkata')), 0);
end;
$$;

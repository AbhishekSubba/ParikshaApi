-- The series a student can use now: a subscription or a plan that has started and has not run out. A plan does not open a draft series.
select app_drop_routine('fn_me_series_subscriptions');

create function fn_me_series_subscriptions(p_student_id uuid, p_now timestamptz)
returns table (series_id uuid, name text, valid_until timestamptz)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    with held as (
        select s.id as held_id,
               s.name as held_name,
               greatest(
                   (select max(u.valid_until)
                    from series_subscriptions u
                    where u.student_id = p_student_id and u.series_id = s.id and u.status = 'active'
                      and u.valid_from <= p_now and u.valid_until > p_now),
                   fn_student_plan_until(p_student_id, s.id, p_now)) as until_at
        from test_series s
        where s.deleted_at is null
    )
    select h.held_id, h.held_name, h.until_at
    from held h
    where h.until_at is not null
    order by h.until_at, h.held_name, h.held_id;
end;
$$;

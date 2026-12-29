-- The series a student can use now: an active subscription that has started and has not run out.
select app_drop_routine('fn_me_series_subscriptions');

create function fn_me_series_subscriptions(p_tenant_id uuid, p_student_id uuid, p_now timestamptz)
returns table (series_id uuid, name text, valid_until timestamptz)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select s.id, s.name, u.valid_until
    from series_subscriptions u
    join test_series s on s.id = u.series_id
    where u.tenant_id = p_tenant_id
      and u.student_id = p_student_id
      and u.status = 'active'
      and u.valid_from <= p_now
      and u.valid_until > p_now
      and s.deleted_at is null
    order by u.valid_until, s.name, s.id;
end;
$$;

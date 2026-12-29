-- The calendar days (India time) on which a student submitted a test since p_since, newest first. The day streak counts these.
select app_drop_routine('fn_me_active_days');

create function fn_me_active_days(p_tenant_id uuid, p_student_id uuid, p_since timestamptz)
returns table (day date)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select distinct (a.submitted_at at time zone 'Asia/Kolkata')::date as d
    from attempts a
    where a.tenant_id = p_tenant_id
      and a.student_id = p_student_id
      and a.status = 'submitted'
      and a.submitted_at >= p_since
    order by d desc;
end;
$$;

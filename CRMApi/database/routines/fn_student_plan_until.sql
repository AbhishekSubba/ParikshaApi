-- Until when a plan of the student opens this series, or null. A plan holds the series itself, or its exam. A whole exam covers its
-- test series, also ones added after the student got the plan. Only a published series is opened: a draft one is not released yet.
select app_drop_routine('fn_student_plan_until');

create function fn_student_plan_until(p_student_id uuid, p_series_id uuid, p_now timestamptz)
returns timestamptz
language sql
stable
as $$
    select max(sp.valid_until)
    from student_plans sp
    join exam_plan_items i on i.plan_id = sp.plan_id
    join test_series s on s.id = p_series_id
    where sp.student_id = p_student_id
      and sp.status = 'active'
      and sp.valid_from <= p_now
      and sp.valid_until > p_now
      and s.deleted_at is null
      and s.status = 'published'
      and (i.series_id = s.id or (i.exam_id = s.exam_id and s.kind = 'test-series'))
$$;

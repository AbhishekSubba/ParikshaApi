-- How many students scored in each band of a test. A band is p_width marks wide and the first one starts at p_origin
-- (which is at or below the lowest score, and below zero when a student lost marks overall). bucket counts from 0.
-- Only bands with students are returned; the service fills in the empty ones.
select app_drop_routine('fn_analytics_distribution');

create function fn_analytics_distribution(
    p_tenant_id uuid,
    p_test_id uuid,
    p_batch_id uuid,
    p_width numeric,
    p_origin numeric)
returns table (bucket integer, students integer)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select floor((r.score - p_origin) / p_width)::integer as bucket, count(*)::integer
    from attempt_results r
    where r.tenant_id = p_tenant_id
      and r.test_id = p_test_id
      and r.is_ranked
      and (p_batch_id is null or r.student_id in (select s.student_id from fn_batch_students(p_tenant_id, p_batch_id) s))
    group by 1
    order by 1;
end;
$$;

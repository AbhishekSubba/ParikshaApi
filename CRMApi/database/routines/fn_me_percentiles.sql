-- The percentile of each first attempt a student has made, whose results have been released, newest first (at most 200).
-- The dashboard draws the trend and the average from this.
select app_drop_routine('fn_me_percentiles');

create function fn_me_percentiles(p_tenant_id uuid, p_student_id uuid)
returns table (test_id uuid, submitted_at timestamptz, percentile numeric)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select r.test_id, r.submitted_at, pc.p
    from attempt_results r
    join tests t on t.id = r.test_id
    cross join lateral (
        select round(100.0 * (count(*) filter (where o.score <= r.score) + 1) / (count(*) + 1), 4) as p
        from attempt_results o
        where o.test_id = r.test_id
          and o.tenant_id = r.tenant_id
          and o.is_ranked
          and o.attempt_id <> r.attempt_id
    ) pc
    where r.tenant_id = p_tenant_id
      and r.student_id = p_student_id
      and r.is_ranked
      and fn_results_visible(t.results_policy, t.results_published_at,
                             fn_test_effective_status(t.status, t.opens_at, t.closes_at))
    order by r.submitted_at desc
    limit 200;
end;
$$;

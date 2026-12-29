-- The lowest and highest score of a test, for sizing the score bands. Zero and zero when nobody has a score.
select app_drop_routine('fn_analytics_score_range');

create function fn_analytics_score_range(p_tenant_id uuid, p_test_id uuid, p_batch_id uuid)
returns table (lowest numeric, highest numeric)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select coalesce(min(r.score), 0), coalesce(max(r.score), 0)
    from attempt_results r
    where r.tenant_id = p_tenant_id
      and r.test_id = p_test_id
      and r.is_ranked
      and (p_batch_id is null or r.student_id in (select s.student_id from fn_batch_students(p_tenant_id, p_batch_id) s));
end;
$$;

-- The average score in each section of a test, and the most a section can give, in the order of the paper.
select app_drop_routine('fn_analytics_sections');

create function fn_analytics_sections(p_tenant_id uuid, p_test_id uuid, p_batch_id uuid)
returns table (name text, average numeric, max_score numeric)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select ts.name,
           coalesce(round(avg(sr.score), 2), 0),
           coalesce(max(sr.max_score), 0)
    from test_sections ts
    left join (select s.section_id, s.score, s.max_score
               from attempt_section_results s
               join attempt_results r on r.attempt_id = s.attempt_id
               where r.tenant_id = p_tenant_id
                 and r.test_id = p_test_id
                 and r.is_ranked
                 and (p_batch_id is null
                      or r.student_id in (select b.student_id from fn_batch_students(p_tenant_id, p_batch_id) b))) sr
           on sr.section_id = ts.id
    where ts.tenant_id = p_tenant_id
      and ts.test_id = p_test_id
    group by ts.id, ts.name, ts.display_order
    order by ts.display_order;
end;
$$;

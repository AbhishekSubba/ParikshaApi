-- The average score of every student who took the test, for each section. Only the first attempt of each student counts.
select app_drop_routine('fn_results_section_averages');

create function fn_results_section_averages(p_tenant_id uuid, p_test_id uuid)
returns table (section_id uuid, average numeric)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select sr.section_id, round(avg(sr.score), 2)
    from attempt_section_results sr
    join attempt_results r on r.attempt_id = sr.attempt_id
    where r.tenant_id = p_tenant_id
      and r.test_id = p_test_id
      and r.is_ranked
    group by sr.section_id;
end;
$$;

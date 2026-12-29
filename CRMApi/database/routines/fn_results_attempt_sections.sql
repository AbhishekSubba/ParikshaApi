-- The saved score of each section of one attempt, in the order of the test. Names come from the test as it is now.
select app_drop_routine('fn_results_attempt_sections');

create function fn_results_attempt_sections(p_tenant_id uuid, p_attempt_id uuid)
returns table (
    section_id uuid,
    name text,
    display_order integer,
    score numeric,
    max_score numeric,
    correct integer,
    partial integer,
    wrong integer,
    skipped integer,
    time_seconds integer)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select s.section_id,
           ts.name,
           ts.display_order::integer,
           s.score,
           s.max_score,
           s.correct::integer,
           s.partial::integer,
           s.wrong::integer,
           s.skipped::integer,
           s.time_seconds
    from attempt_section_results s
    join test_sections ts on ts.id = s.section_id
    where s.tenant_id = p_tenant_id
      and s.attempt_id = p_attempt_id
    order by ts.display_order, s.section_id;
end;
$$;

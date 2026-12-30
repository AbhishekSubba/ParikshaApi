-- The sections of a test with how many questions each really holds, for the brief. max_attempt_questions is set for
-- "answer any 5 of 10": only that many answers count.
select app_drop_routine('fn_attempts_brief_sections');

create function fn_attempts_brief_sections(p_tenant_id uuid, p_test_id uuid)
returns table (id uuid, name text, display_order integer, question_count integer, max_attempt_questions integer)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select s.id, s.name, s.display_order::integer,
           (select count(*)::integer from test_questions tq where tq.section_id = s.id),
           s.max_attempt_questions::integer
    from test_sections s
    where s.tenant_id = p_tenant_id
      and s.test_id = p_test_id
    order by s.display_order;
end;
$$;

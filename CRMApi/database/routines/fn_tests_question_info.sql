-- What the test builder needs to know about some questions: where they belong and whether they can be used.
-- A question that does not exist, or belongs to another institute, is simply missing from the result.
select app_drop_routine('fn_tests_question_info');

create function fn_tests_question_info(p_tenant_id uuid, p_ids uuid[])
returns table (
    id uuid,
    family text,
    subject_name text,
    topic_name text,
    type text,
    status text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select q.id, q.family, sb.name, tp.name, q.type, q.status
    from questions q
    join subjects sb on sb.id = q.subject_id
    join topics tp on tp.id = q.topic_id
    where q.tenant_id = p_tenant_id
      and q.deleted_at is null
      and q.id = any (coalesce(p_ids, array[]::uuid[]));
end;
$$;

-- One page of reports about questions, newest first. p_status is open, resolved or null for both.
-- p_category is wrong-key, wrong-solution, unclear, typo, other or null for all.
-- p_subject_ids limits the list to those subjects (a teacher who was limited to some subjects); null is no limit.
-- total_count is the number that match, not the number on the page.
select app_drop_routine('fn_issues_list');

create function fn_issues_list(
    p_tenant_id uuid,
    p_status text,
    p_category text,
    p_subject_ids uuid[],
    p_offset integer,
    p_limit integer)
returns table (
    id uuid,
    question_id uuid,
    question_no bigint,
    stem_preview text,
    subject text,
    topic text,
    test_name text,
    category text,
    note text,
    student_name text,
    status text,
    created_at timestamptz,
    total_count bigint)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select i.id,
           i.question_id,
           q.question_no,
           left(q.stem_text, 160),
           su.name,
           tp.name,
           t.name,
           i.category,
           i.note,
           u.full_name,
           i.status,
           i.created_at,
           count(*) over ()
    from question_issues i
    join questions q on q.id = i.question_id
    join subjects su on su.id = q.subject_id
    join topics tp on tp.id = q.topic_id
    join tests t on t.id = i.test_id
    join users u on u.id = i.student_id
    where i.tenant_id = p_tenant_id
      and (p_status is null or i.status = p_status)
      and (p_category is null or i.category = p_category)
      and (p_subject_ids is null or q.subject_id = any (p_subject_ids))
    order by i.created_at desc, i.id
    offset greatest(coalesce(p_offset, 0), 0)
    limit greatest(coalesce(p_limit, 20), 1);
end;
$$;

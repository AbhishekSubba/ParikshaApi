-- The bookmarks a student has among the questions of one test, so the review can show which are saved.
select app_drop_routine('fn_results_bookmark_ids');

create function fn_results_bookmark_ids(p_tenant_id uuid, p_student_id uuid, p_test_id uuid)
returns table (question_id uuid, bookmark_id uuid)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select b.question_id, b.id
    from bookmarks b
    where b.tenant_id = p_tenant_id
      and b.student_id = p_student_id
      and b.deleted_at is null
      and exists (select 1 from test_questions tq where tq.test_id = p_test_id and tq.question_id = b.question_id)
    order by b.question_id;
end;
$$;

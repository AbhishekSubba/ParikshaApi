-- Appends questions to the sections of a test that has not opened. The two arrays line up: question i goes
-- into section i. p_status is the status the service decided the test has afterwards,
-- and p_review_status where it stands in the checking (null: no change).
-- Returns false for an unknown test. Raises PK020 when the test has opened.
select app_drop_routine('fn_tests_add_questions');

create function fn_tests_add_questions(
    p_tenant_id uuid,
    p_user_id uuid,
    p_test_id uuid,
    p_section_ids uuid[],
    p_question_ids uuid[],
    p_status text,
    p_review_status text default null)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
declare
    v_item record;
    v_next integer;
begin
    perform 1 from tests t where t.id = p_test_id and t.tenant_id = p_tenant_id and t.deleted_at is null for update;
    if not found then
        return false;
    end if;

    if fn_test_is_open(p_test_id) then
        raise exception 'This test is open or finished, so it can no longer be changed.' using errcode = 'PK020';
    end if;

    for v_item in
        select a.section_id, a.question_id
        from unnest(p_section_ids, p_question_ids) with ordinality as a(section_id, question_id, ord)
        order by a.ord
    loop
        select coalesce(max(tq.display_order), 0) + 1 into v_next
        from test_questions tq
        where tq.section_id = v_item.section_id;

        insert into test_questions (tenant_id, test_id, section_id, question_id, display_order)
        select p_tenant_id, p_test_id, v_item.section_id, q.id, v_next
        from questions q
        where q.id = v_item.question_id
          and q.tenant_id = p_tenant_id
          and q.deleted_at is null
        on conflict (test_id, question_id) do nothing;
    end loop;

    update tests t
    -- Whether it may stay scheduled is decided on the row as it is now, under the lock.
    set status = case when coalesce(p_review_status, t.review_status) = 'approved' then p_status else 'draft' end,
        review_status = coalesce(p_review_status, t.review_status),
        updated_by = p_user_id
    where t.id = p_test_id;

    return true;
end;
$$;

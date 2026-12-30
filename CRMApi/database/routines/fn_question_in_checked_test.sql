-- True when a question is in a test that waits for an Admin, or that an Admin approved and that has not ended. A teacher may not change
-- such a question: what was checked has to be what students get. Copies of a passage question share the passage, so a question also counts
-- when another question with the same passage is in such a test.
select app_drop_routine('fn_question_in_checked_test');

create function fn_question_in_checked_test(p_tenant_id uuid, p_id uuid)
returns boolean
language sql
stable
as $$
    select exists (
        select 1
        from test_questions tq
        join tests t on t.id = tq.test_id
        where (tq.question_id = p_id
               or tq.question_id in (
                   select other.id
                   from questions mine
                   join questions other on other.passage_id = mine.passage_id and other.tenant_id = p_tenant_id
                   where mine.id = p_id and mine.tenant_id = p_tenant_id))
          and tq.tenant_id = p_tenant_id
          and t.deleted_at is null
          and t.review_status in ('submitted', 'approved')
          and fn_test_effective_status(t.status, t.opens_at, t.closes_at) not in ('closed', 'archived'))
$$;

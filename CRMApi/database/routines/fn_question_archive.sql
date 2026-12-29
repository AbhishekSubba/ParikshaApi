-- Archives questions. An archived question cannot be added to a new test, but tests that already have
-- it keep it. Returns how many questions were found.
select app_drop_routine('fn_question_archive');

create function fn_question_archive(p_tenant_id uuid, p_user_id uuid, p_ids uuid[])
returns integer
language plpgsql
as $$
declare
    v_count integer;
begin
    update questions q
    set status = 'archived', updated_by = p_user_id
    where q.tenant_id = p_tenant_id
      and q.deleted_at is null
      and q.id = any (coalesce(p_ids, array[]::uuid[]));

    get diagnostics v_count = row_count;
    return v_count;
end;
$$;

-- How a question is used, for the service to decide between editing it in place and copying it.
-- Returns no row for an unknown question.
-- Written in plpgsql so it is not checked until it runs: it calls routines that may be created after it
-- on a first start.
select app_drop_routine('fn_question_usage');

create function fn_question_usage(p_tenant_id uuid, p_id uuid)
returns table (used_in_tests integer, is_locked boolean)
language plpgsql
stable
as $$
begin
    return query
    select fn_question_used_in_tests(q.id), fn_question_is_locked(q.id)
    from questions q
    where q.id = p_id
      and q.tenant_id = p_tenant_id
      and q.deleted_at is null;
end;
$$;

-- The students who joined a batch most recently, newest first.
select app_drop_routine('fn_batches_recent_students');

create function fn_batches_recent_students(p_tenant_id uuid, p_batch_id uuid, p_limit integer)
returns table (id uuid, full_name text, joined_on date)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select u.id, u.full_name, m.joined_on
    from batch_students m
    join users u on u.id = m.student_id and u.deleted_at is null
    where m.tenant_id = p_tenant_id
      and m.batch_id = p_batch_id
      and m.left_on is null
    order by m.joined_on desc, m.created_at desc, u.id
    limit greatest(coalesce(p_limit, 10), 1);
end;
$$;

-- The students of one batch, as they are now.
select app_drop_routine('fn_batch_students');

create function fn_batch_students(p_tenant_id uuid, p_batch_id uuid)
returns table (student_id uuid)
language sql
stable
as $$
    select m.student_id
    from batch_students m
    where m.tenant_id = p_tenant_id and m.batch_id = p_batch_id and m.left_on is null
$$;

-- The name of the batch a student is in, or null.
select app_drop_routine('fn_student_batch_name');

create function fn_student_batch_name(p_tenant_id uuid, p_student_id uuid)
returns text
language sql
stable
as $$
    select b.name
    from batch_students m
    join batches b on b.id = m.batch_id and b.deleted_at is null
    where m.tenant_id = p_tenant_id and m.student_id = p_student_id and m.left_on is null
$$;

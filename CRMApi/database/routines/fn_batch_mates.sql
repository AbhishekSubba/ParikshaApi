-- The students who share a batch with this student, the student included. No rows for a student who is in no batch.
select app_drop_routine('fn_batch_mates');

create function fn_batch_mates(p_tenant_id uuid, p_student_id uuid)
returns table (student_id uuid)
language sql
stable
as $$
    select m.student_id
    from batch_students me
    join batch_students m on m.batch_id = me.batch_id and m.left_on is null
    where me.tenant_id = p_tenant_id and me.student_id = p_student_id and me.left_on is null
$$;

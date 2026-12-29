-- True when the student is in a batch that the test is open to (tests.access_mode = 'batches').
select app_drop_routine('fn_test_batch_access');

create function fn_test_batch_access(p_tenant_id uuid, p_test_id uuid, p_student_id uuid)
returns boolean
language sql
stable
as $$
    select exists (
        select 1
        from test_batches tb
        join batch_students m on m.batch_id = tb.batch_id and m.left_on is null
        where tb.tenant_id = p_tenant_id
          and tb.test_id = p_test_id
          and m.student_id = p_student_id)
$$;

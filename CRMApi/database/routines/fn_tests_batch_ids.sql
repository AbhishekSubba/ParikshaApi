-- The batches a test is open to, when its access mode is "batches".
select app_drop_routine('fn_tests_batch_ids');

create function fn_tests_batch_ids(p_tenant_id uuid, p_test_id uuid)
returns table (batch_id uuid)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select b.batch_id
    from test_batches b
    where b.tenant_id = p_tenant_id
      and b.test_id = p_test_id
    order by b.batch_id;
end;
$$;

-- True when the institute has this batch. (Module 6: the real body. The signature is the one Module 5 used.)
select app_drop_routine('fn_batch_exists');

create function fn_batch_exists(p_tenant_id uuid, p_batch_id uuid)
returns boolean
language sql
stable
as $$
    select exists (select 1 from batches b
                   where b.id = p_batch_id and b.tenant_id = p_tenant_id and b.deleted_at is null)
$$;

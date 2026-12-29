-- The test series linked to each of these batches.
select app_drop_routine('fn_batches_series');

create function fn_batches_series(p_tenant_id uuid, p_batch_ids uuid[])
returns table (batch_id uuid, series_id uuid, name text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select bs.batch_id, s.id, s.name
    from batch_series bs
    join test_series s on s.id = bs.series_id and s.deleted_at is null
    where bs.tenant_id = p_tenant_id
      and bs.batch_id = any (coalesce(p_batch_ids, array[]::uuid[]))
    order by bs.batch_id, s.name, s.id;
end;
$$;

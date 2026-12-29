-- The coupons of some series.
select app_drop_routine('fn_coupons_list');

create function fn_coupons_list(p_tenant_id uuid, p_series_ids uuid[])
returns table (
    id uuid,
    series_id uuid,
    code text,
    kind text,
    value numeric,
    used_count integer,
    max_uses integer,
    active boolean,
    starts_at timestamptz,
    ends_at timestamptz)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select c.id, c.series_id, c.code, c.kind, c.value, c.used_count, c.max_uses, c.active, c.starts_at, c.ends_at
    from series_coupons c
    where c.tenant_id = p_tenant_id
      and c.deleted_at is null
      and c.series_id = any (coalesce(p_series_ids, array[]::uuid[]))
    order by c.created_at, c.id;
end;
$$;

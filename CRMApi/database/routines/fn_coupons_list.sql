-- The coupons of some series and of some yearly exam plans.
select app_drop_routine('fn_coupons_list');

create function fn_coupons_list(p_series_ids uuid[], p_exam_plan_ids uuid[] default null)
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
    ends_at timestamptz,
    exam_plan_id uuid)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select c.id, c.series_id, c.code, c.kind, c.value, c.used_count, c.max_uses, c.active, c.starts_at, c.ends_at, c.exam_plan_id
    from series_coupons c
    where c.deleted_at is null
      and (c.series_id = any (coalesce(p_series_ids, array[]::uuid[])) or c.exam_plan_id = any (coalesce(p_exam_plan_ids, array[]::uuid[])))
    order by c.created_at, c.id;
end;
$$;

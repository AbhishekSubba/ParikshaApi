-- Changes the price, MRP, validity and free tests. People who already bought keep what they paid,
-- because a subscription stores its own dates and amount. Returns false for an unknown series.
select app_drop_routine('fn_series_update_pricing');

create function fn_series_update_pricing(
    p_tenant_id uuid,
    p_user_id uuid,
    p_id uuid,
    p_price numeric,
    p_mrp numeric,
    p_validity_months integer,
    p_free_test_count integer)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
begin
    update test_series s
    set price = p_price,
        mrp = p_mrp,
        validity_months = p_validity_months,
        free_test_count = p_free_test_count,
        updated_by = p_user_id
    where s.id = p_id
      and s.tenant_id = p_tenant_id
      and s.deleted_at is null;

    return found;
end;
$$;

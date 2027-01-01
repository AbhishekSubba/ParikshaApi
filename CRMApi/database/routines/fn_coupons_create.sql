-- Adds a coupon for a series or for a yearly exam plan. A code already in use raises unique_violation (constraint ux_series_coupons_code).
select app_drop_routine('fn_coupons_create');

create function fn_coupons_create(
    p_user_id uuid,
    p_id uuid,
    p_series_id uuid,
    p_code text,
    p_kind text,
    p_value numeric,
    p_ends_at timestamptz,
    p_max_uses integer,
    p_exam_plan_id uuid default null)
returns void
language plpgsql
as $$
begin
    insert into series_coupons (id, series_id, code, kind, value, ends_at, max_uses, created_by, exam_plan_id)
    values (p_id, p_series_id, upper(btrim(p_code)), p_kind, p_value, p_ends_at, p_max_uses, p_user_id, p_exam_plan_id);
end;
$$;

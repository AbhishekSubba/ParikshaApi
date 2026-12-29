-- Writes down an online payment that is waiting for the student: a test series, or money towards the fee plan.
-- The Razorpay order already exists; p_order_id is its id. Returns:
--   ok | series_not_found | plan_not_found | exceeds_balance (a fee payment above what is still owed)
-- A series payment keeps the price, the discount and the coupon so the receipt and the refund are exact.
select app_drop_routine('fn_payments_create');

create function fn_payments_create(
    p_tenant_id uuid,
    p_id uuid,
    p_student_id uuid,
    p_kind text,
    p_series_id uuid,
    p_coupon_id uuid,
    p_list_price numeric,
    p_discount numeric,
    p_amount numeric,
    p_order_id text)
returns text
language plpgsql
as $$
#variable_conflict use_column
declare
    v_plan uuid;
    v_total numeric;
    v_paid numeric;
begin
    if p_kind = 'series' then
        if not exists (select 1 from test_series s
                       where s.id = p_series_id and s.tenant_id = p_tenant_id and s.deleted_at is null and s.status = 'published') then
            return 'series_not_found';
        end if;

        insert into payments (id, tenant_id, student_id, kind, status, mode, amount, series_id, coupon_id, list_price, discount, razorpay_order_id)
        values (p_id, p_tenant_id, p_student_id, 'series', 'created', 'online', p_amount, p_series_id, p_coupon_id, p_list_price, p_discount, p_order_id);
        return 'ok';
    end if;

    select fp.id, fp.total_fee into v_plan, v_total
    from fee_plans fp
    where fp.tenant_id = p_tenant_id and fp.student_id = p_student_id and fp.status = 'active' and fp.deleted_at is null;
    if not found then
        return 'plan_not_found';
    end if;

    select coalesce(sum(i.paid_amount), 0) into v_paid from fee_instalments i where i.plan_id = v_plan;
    if p_amount > v_total - v_paid then
        return 'exceeds_balance';
    end if;

    insert into payments (id, tenant_id, student_id, kind, status, mode, amount, plan_id, razorpay_order_id)
    values (p_id, p_tenant_id, p_student_id, 'fee', 'created', 'online', p_amount, v_plan, p_order_id);
    return 'ok';
end;
$$;

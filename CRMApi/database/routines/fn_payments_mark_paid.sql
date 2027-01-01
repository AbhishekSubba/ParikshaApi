-- Razorpay says the money arrived. Marks the payment paid and does what it was for, all in one transaction:
--   a series payment gives the student the series for its validity (extending a series they already have) and counts the coupon;
--   an exam plan payment gives the student the plan (from the day the one they have ends) and counts the coupon;
--   a fee payment is spread over the open instalments, oldest first.
-- Then the receipt is issued. Safe to call again, from the student's browser and from the webhook: the second call changes
-- nothing and returns the same receipt. A payment that was marked failed or abandoned is paid after all when the money did arrive.
-- Returns one row: ok (newly_paid says whether this call did the work) | not_found | refunded
select app_drop_routine('fn_payments_mark_paid');

create function fn_payments_mark_paid(
    p_payment_id uuid,
    p_razorpay_payment_id text,
    p_method text,
    p_paid_at timestamptz)
returns table (code text, newly_paid boolean, receipt_id uuid, receipt_number text)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_pay payments%rowtype;
    v_paid_on date;
    v_months integer;
    v_receipt record;
begin
    select * into v_pay from payments p where p.id = p_payment_id for update;
    if not found then
        return query select 'not_found'::text, false, null::uuid, null::text;
        return;
    end if;
    if v_pay.status = 'refunded' then
        return query select 'refunded'::text, false, null::uuid, null::text;
        return;
    end if;

    if v_pay.status = 'paid' then
        select r.id, r.number into v_receipt
        from receipts r where r.payment_id = p_payment_id and r.doc_type <> 'credit-note';
        return query select 'ok'::text, false, v_receipt.id, v_receipt.number;
        return;
    end if;

    v_paid_on := (p_paid_at at time zone 'Asia/Kolkata')::date;

    update payments p
    set status = 'paid',
        razorpay_payment_id = coalesce(p_razorpay_payment_id, p.razorpay_payment_id),
        method = coalesce(nullif(btrim(p_method), ''), p.method),
        paid_at = p_paid_at,
        paid_on = v_paid_on,
        failure_reason = null
    where p.id = p_payment_id;

    if v_pay.kind = 'series' then
        select s.validity_months into v_months from test_series s where s.id = v_pay.series_id;

        perform fn_subscriptions_grant(null, v_pay.student_id, v_pay.series_id, 'purchase', p_payment_id,
                                       v_pay.coupon_id, v_pay.amount, p_paid_at, p_paid_at + make_interval(months => v_months));
    elsif v_pay.kind = 'plan' then
        perform fn_student_plans_give(null, v_pay.student_id, v_pay.exam_plan_id, v_pay.amount, p_paid_at, p_payment_id);
    else
        perform 1 from fee_plans fp where fp.id = v_pay.plan_id for update;
        perform fn_fees_allocate(v_pay.plan_id, p_payment_id, v_pay.amount, v_paid_on);
    end if;

    if v_pay.coupon_id is not null then
        update series_coupons c set used_count = c.used_count + 1 where c.id = v_pay.coupon_id;
    end if;

    select * into v_receipt from fn_receipts_issue(p_payment_id);
    return query select 'ok'::text, true, v_receipt.receipt_id, v_receipt.receipt_number;
end;
$$;

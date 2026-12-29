-- One payment, found by its id, its Razorpay order or its Razorpay payment. No row when none matches.
select app_drop_routine('fn_payments_find');

create function fn_payments_find(p_tenant_id uuid, p_id uuid, p_order_id text, p_razorpay_payment_id text)
returns table (
    id uuid,
    student_id uuid,
    kind text,
    status text,
    mode text,
    amount numeric,
    series_id uuid,
    plan_id uuid,
    razorpay_order_id text,
    razorpay_payment_id text,
    refunded_amount numeric)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select p.id, p.student_id, p.kind, p.status, p.mode, p.amount, p.series_id, p.plan_id,
           p.razorpay_order_id, p.razorpay_payment_id, p.refunded_amount
    from payments p
    where p.tenant_id = p_tenant_id
      and ((p_id is not null and p.id = p_id)
           or (p_order_id is not null and p.razorpay_order_id = p_order_id)
           or (p_razorpay_payment_id is not null and p.razorpay_payment_id = p_razorpay_payment_id))
    order by p.created_at desc
    limit 1;
end;
$$;

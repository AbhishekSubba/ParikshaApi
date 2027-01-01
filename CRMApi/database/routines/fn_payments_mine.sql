-- A student's payments, newest first, for the payment history.
--   title    the series or exam plan name, or "Course fee"
--   occurred the day it was paid, or the day it was tried
select app_drop_routine('fn_payments_mine');

create function fn_payments_mine(p_student_id uuid)
returns table (
    id uuid,
    title text,
    amount numeric,
    status text,
    method text,
    occurred_on date,
    note text,
    series_slug text,
    receipt_id uuid,
    receipt_number text,
    exam_plan_id uuid)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select p.id,
           case p.kind when 'series' then s.name when 'plan' then ep.name else 'Course fee' end,
           p.amount,
           p.status,
           coalesce(p.method, case p.mode when 'online' then 'Online' when 'upi' then 'UPI' when 'card' then 'Card'
                                          when 'cash' then 'Cash' when 'cheque' then 'Cheque' else 'Bank transfer' end),
           coalesce(p.paid_on, (p.created_at at time zone 'Asia/Kolkata')::date),
           coalesce(p.failure_reason, p.refund_reason, p.note),
           case p.kind when 'series' then s.slug end,
           r.id, r.number, p.exam_plan_id
    from payments p
    left join test_series s on s.id = p.series_id
    left join exam_plans ep on ep.id = p.exam_plan_id
    left join receipts r on r.payment_id = p.id and r.doc_type <> 'credit-note'
    where p.student_id = p_student_id
    order by p.created_at desc, p.id
    limit 200;
end;
$$;

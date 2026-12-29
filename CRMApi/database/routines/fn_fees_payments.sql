-- The money received for a student's plan, oldest first, each with its receipt.
select app_drop_routine('fn_fees_payments');

create function fn_fees_payments(p_tenant_id uuid, p_student_id uuid)
returns table (
    payment_id uuid,
    receipt_id uuid,
    receipt_number text,
    amount numeric,
    paid_on date,
    mode text,
    method text,
    reference text,
    recorded_by text,
    status text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select py.id, r.id, r.number, py.amount, py.paid_on, py.mode, py.method, py.reference,
           coalesce(u.full_name, 'Online'), py.status
    from fee_plans fp
    join payments py on py.plan_id = fp.id and py.status in ('paid', 'refunded')
    left join receipts r on r.payment_id = py.id and r.doc_type <> 'credit-note'
    left join users u on u.id = py.recorded_by
    where fp.tenant_id = p_tenant_id and fp.student_id = p_student_id and fp.status = 'active' and fp.deleted_at is null
    order by py.paid_on, r.number, py.id;
end;
$$;

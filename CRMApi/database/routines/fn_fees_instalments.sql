-- The instalments of a student's plan, in order, each with its status and the receipts that paid it.
--   paid | overdue | due-soon (within seven days) | upcoming
select app_drop_routine('fn_fees_instalments');

create function fn_fees_instalments(p_tenant_id uuid, p_student_id uuid, p_today date)
returns table (
    no integer,
    amount numeric,
    paid_amount numeric,
    due_on date,
    paid_on date,
    status text,
    receipt_numbers text[])
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select i.no::integer, i.amount, i.paid_amount, i.due_on, i.paid_on,
           case when i.paid_amount >= i.amount then 'paid'
                when i.due_on < p_today then 'overdue'
                when i.due_on <= p_today + 7 then 'due-soon'
                else 'upcoming' end,
           coalesce((select array_agg(distinct r.number order by r.number)
                     from payment_allocations pa
                     join receipts r on r.payment_id = pa.payment_id and r.doc_type <> 'credit-note'
                     where pa.instalment_id = i.id), array[]::text[])
    from fee_plans fp
    join fee_instalments i on i.plan_id = fp.id
    where fp.tenant_id = p_tenant_id and fp.student_id = p_student_id and fp.status = 'active' and fp.deleted_at is null
    order by i.no;
end;
$$;

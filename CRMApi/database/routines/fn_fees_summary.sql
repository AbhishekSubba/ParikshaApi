-- The numbers above the fees table, for every student on a plan.
--   collected_this_month  fee payments paid in the month of p_today (net of refunds)
--   due_this_week         what the first open instalment still asks, for plans that are "due soon"
--   overdue               what is still unpaid on instalments that are late
select app_drop_routine('fn_fees_summary');

create function fn_fees_summary(p_tenant_id uuid, p_today date)
returns table (
    students_on_plans integer,
    collected_this_month numeric,
    payments_this_month integer,
    due_this_week numeric,
    due_this_week_students integer,
    overdue numeric,
    overdue_students integer,
    total_balance numeric)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    with plans as (
        select fp.id, fp.total_fee,
               coalesce(sum(i.paid_amount), 0) as paid,
               coalesce(sum(i.amount - i.paid_amount) filter (where i.paid_amount < i.amount and i.due_on < p_today), 0) as late_amount,
               count(*) filter (where i.paid_amount < i.amount and i.due_on < p_today) as late_count,
               (array_agg(i.amount - i.paid_amount order by i.no) filter (where i.paid_amount < i.amount))[1] as next_amount,
               (array_agg(i.due_on order by i.no) filter (where i.paid_amount < i.amount))[1] as next_due
        from fee_plans fp
        join fee_instalments i on i.plan_id = fp.id
        where fp.tenant_id = p_tenant_id and fp.status = 'active' and fp.deleted_at is null
        group by fp.id, fp.total_fee
    ),
    month as (
        select coalesce(sum(py.amount), 0) as collected, count(*)::integer as n
        from payments py
        where py.tenant_id = p_tenant_id and py.kind = 'fee' and py.status = 'paid'
          and py.paid_on >= date_trunc('month', p_today)::date
          and py.paid_on < (date_trunc('month', p_today) + interval '1 month')::date
    )
    select count(*)::integer,
           (select m.collected from month m),
           (select m.n from month m),
           coalesce(sum(p.next_amount) filter (where p.late_count = 0 and p.next_due <= p_today + 7), 0),
           (count(*) filter (where p.late_count = 0 and p.next_due <= p_today + 7))::integer,
           coalesce(sum(p.late_amount), 0),
           (count(*) filter (where p.late_count > 0))::integer,
           coalesce(sum(p.total_fee - p.paid), 0)
    from plans p;
end;
$$;

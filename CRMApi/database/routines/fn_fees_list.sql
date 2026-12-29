-- One row for each student on a fee plan, for the fees table, the plan page and the CSV. Pass a student id for one student.
--   p_today   today in India. An instalment is overdue the day after its due date, "due soon" within seven days.
--   p_status  paid-in-full | on-track | due-soon | overdue, or null
--   p_search  part of the student's name, or part of a receipt number the plan has
--   p_limit   null returns every row
-- The plan's status: paid-in-full when nothing is open; overdue when any instalment is late; due-soon when the first open
-- instalment is due within seven days; on-track otherwise. Overdue first, then due soon, then the rest, by next due day.
select app_drop_routine('fn_fees_list');

create function fn_fees_list(
    p_tenant_id uuid,
    p_student_id uuid,
    p_batch_id uuid,
    p_status text,
    p_search text,
    p_today date,
    p_offset integer,
    p_limit integer)
returns table (
    total bigint,
    student_id uuid,
    student_name text,
    batch_id uuid,
    batch_name text,
    total_fee numeric,
    paid numeric,
    balance numeric,
    next_no integer,
    next_amount numeric,
    next_due_on date,
    status text,
    whatsapp_opt_in boolean)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    with f as (
        select fp.student_id,
               u.full_name as student_name,
               fp.batch_id,
               b.name as batch_name,
               fp.total_fee,
               s.paid,
               fp.total_fee - s.paid as balance,
               nx.no as next_no,
               nx.amount - nx.paid_amount as next_amount,
               nx.due_on as next_due_on,
               case
                   when nx.no is null then 'paid-in-full'
                   when s.late > 0 then 'overdue'
                   when nx.due_on <= p_today + 7 then 'due-soon'
                   else 'on-track'
               end as status,
               coalesce(sp.whatsapp_reminders, true) as whatsapp_opt_in
        from fee_plans fp
        join users u on u.id = fp.student_id and u.deleted_at is null
        left join student_profiles sp on sp.user_id = fp.student_id
        left join batches b on b.id = fp.batch_id
        cross join lateral (
            select coalesce(sum(i.paid_amount), 0) as paid,
                   count(*) filter (where i.paid_amount < i.amount and i.due_on < p_today) as late
            from fee_instalments i where i.plan_id = fp.id
        ) s
        left join lateral (
            select i.no::integer as no, i.amount, i.paid_amount, i.due_on
            from fee_instalments i
            where i.plan_id = fp.id and i.paid_amount < i.amount
            order by i.no
            limit 1
        ) nx on true
        where fp.tenant_id = p_tenant_id
          and fp.status = 'active'
          and fp.deleted_at is null
          and (p_student_id is null or fp.student_id = p_student_id)
          and (p_batch_id is null or fp.batch_id = p_batch_id)
          and (nullif(btrim(p_search), '') is null
               or position(lower(btrim(p_search)) in lower(u.full_name)) > 0
               or exists (select 1
                          from payments py
                          join receipts r on r.payment_id = py.id
                          where py.plan_id = fp.id and position(lower(btrim(p_search)) in lower(r.number)) > 0))
    )
    select count(*) over (), f.student_id, f.student_name, f.batch_id, f.batch_name, f.total_fee, f.paid, f.balance,
           f.next_no, f.next_amount, f.next_due_on, f.status, f.whatsapp_opt_in
    from f
    where p_status is null or f.status = p_status
    order by case f.status when 'overdue' then 0 when 'due-soon' then 1 when 'on-track' then 2 else 3 end,
             f.next_due_on nulls last, lower(f.student_name), f.student_id
    offset greatest(coalesce(p_offset, 0), 0) limit p_limit;
end;
$$;

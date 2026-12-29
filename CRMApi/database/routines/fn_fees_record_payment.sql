-- Writes down money that came in outside Razorpay (cash, UPI, card, bank transfer, cheque), spreads it over the
-- instalments, oldest first, and issues the receipt. The payment is paid from the start. Returns one row:
--   ok (receipt_id and receipt_number are set) | plan_not_found | exceeds_balance (balance is what is still owed)
select app_drop_routine('fn_fees_record_payment');

create function fn_fees_record_payment(
    p_tenant_id uuid,
    p_student_id uuid,
    p_actor_id uuid,
    p_payment_id uuid,
    p_amount numeric,
    p_mode text,
    p_paid_on date,
    p_reference text,
    p_note text)
returns table (code text, balance numeric, receipt_id uuid, receipt_number text)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_plan uuid;
    v_total numeric;
    v_paid numeric;
    v_balance numeric;
    v_receipt record;
begin
    select fp.id, fp.total_fee into v_plan, v_total
    from fee_plans fp
    where fp.tenant_id = p_tenant_id and fp.student_id = p_student_id and fp.status = 'active' and fp.deleted_at is null
    for update;

    if not found then
        return query select 'plan_not_found'::text, null::numeric, null::uuid, null::text;
        return;
    end if;

    select coalesce(sum(i.paid_amount), 0) into v_paid from fee_instalments i where i.plan_id = v_plan;
    v_balance := v_total - v_paid;

    if p_amount > v_balance then
        return query select 'exceeds_balance'::text, v_balance, null::uuid, null::text;
        return;
    end if;

    insert into payments (id, tenant_id, student_id, kind, status, mode, method, amount, plan_id, reference,
                          paid_on, paid_at, recorded_by, note)
    values (p_payment_id, p_tenant_id, p_student_id, 'fee', 'paid', p_mode, null, p_amount, v_plan, nullif(btrim(p_reference), ''),
            p_paid_on, now(), p_actor_id, nullif(btrim(p_note), ''));

    perform fn_fees_allocate(p_tenant_id, v_plan, p_payment_id, p_amount, p_paid_on);

    select * into v_receipt from fn_receipts_issue(p_tenant_id, p_payment_id);

    return query select 'ok'::text, v_balance - p_amount, v_receipt.receipt_id, v_receipt.receipt_number;
end;
$$;

-- The student's payment failed at Razorpay. Only a payment that is still waiting becomes failed.
-- A later success for the same order still marks it paid. Returns true when the payment was changed.
select app_drop_routine('fn_payments_mark_failed');

create function fn_payments_mark_failed(p_tenant_id uuid, p_payment_id uuid, p_reason text)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
declare
    v_changed integer;
begin
    update payments p
    set status = 'failed', failure_reason = left(nullif(btrim(p_reason), ''), 300)
    where p.id = p_payment_id and p.tenant_id = p_tenant_id and p.status = 'created';

    get diagnostics v_changed = row_count;
    return v_changed > 0;
end;
$$;

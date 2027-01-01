-- Gives a whole payment back. Marks it refunded and issues a credit note that takes back the receipt. Also:
--   a series payment: the series the payment gave is taken away (the subscription it created is revoked) and the coupon use is counted back;
--   an exam plan payment: the plan it gave is taken away, and the coupon use is counted back;
--   a fee payment: what it paid on each instalment is taken off again.
-- Safe to call twice (Razorpay may tell us too): the second call finds it refunded and says so. Returns one row:
--   ok | not_found | not_paid (it was never paid) | already_refunded
-- credit_note_number is set for ok and already_refunded.
select app_drop_routine('fn_payments_refund');

create function fn_payments_refund(
    p_payment_id uuid,
    p_actor_id uuid,
    p_reason text,
    p_razorpay_refund_id text)
returns table (code text, credit_note_number text)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_pay payments%rowtype;
    v_t platform_profile%rowtype;
    v_rec receipts%rowtype;
    v_today date := (now() at time zone 'Asia/Kolkata')::date;
    v_fy integer;
    v_seq integer;
    v_number text;
    v_alloc record;
begin
    select * into v_pay from payments p where p.id = p_payment_id for update;
    if not found then
        return query select 'not_found'::text, null::text;
        return;
    end if;
    if v_pay.status = 'refunded' then
        return query select 'already_refunded'::text, (select r.number from receipts r where r.payment_id = p_payment_id and r.doc_type = 'credit-note');
        return;
    end if;
    if v_pay.status <> 'paid' then
        return query select 'not_paid'::text, null::text;
        return;
    end if;

    select * into v_rec from receipts r where r.payment_id = p_payment_id and r.doc_type <> 'credit-note';
    if not found then
        -- A paid payment always has a receipt. If it is missing, something is wrong and nothing is changed.
        return query select 'not_paid'::text, null::text;
        return;
    end if;

    update payments p
    set status = 'refunded', refunded_amount = p.amount, refunded_at = now(), refund_reason = left(nullif(btrim(p_reason), ''), 300),
        razorpay_refund_id = coalesce(p_razorpay_refund_id, p.razorpay_refund_id)
    where p.id = p_payment_id;

    if v_pay.kind = 'series' then
        update series_subscriptions s
        set status = 'revoked'
        where s.payment_id = p_payment_id and s.status = 'active';
    elsif v_pay.kind = 'plan' then
        perform fn_student_plans_revoke(p_actor_id, sp.id) from student_plans sp where sp.payment_id = p_payment_id;
    else
        for v_alloc in
            select a.instalment_id, a.amount from payment_allocations a where a.payment_id = p_payment_id
        loop
            update fee_instalments i
            set paid_amount = greatest(i.paid_amount - v_alloc.amount, 0),
                paid_on = case when i.paid_amount - v_alloc.amount < i.amount then null else i.paid_on end
            where i.id = v_alloc.instalment_id;
        end loop;
    end if;

    if v_pay.coupon_id is not null then
        update series_coupons c set used_count = greatest(c.used_count - 1, 0) where c.id = v_pay.coupon_id;
    end if;

    select * into v_t from platform_profile;
    v_fy := extract(year from v_today)::integer - case when extract(month from v_today) < 4 then 1 else 0 end;

    insert into receipt_counters (doc_type, fy, last_seq)
    values ('credit-note', v_fy, 0)
    on conflict (doc_type, fy) do nothing;

    update receipt_counters c
    set last_seq = c.last_seq + 1
    where c.doc_type = 'credit-note' and c.fy = v_fy
    returning c.last_seq into v_seq;

    v_number := 'CN/' || lpad((v_fy % 100)::text, 2, '0') || lpad(((v_fy + 1) % 100)::text, 2, '0') || '/' || lpad(v_seq::text, 6, '0');

    -- A credit note repeats the amounts of the receipt it takes back.
    insert into receipts (payment_id, doc_type, number, fy, seq, issued_on, student_id, student_name, description,
                          total, taxable, gst_rate, cgst, sgst, igst, place_of_supply,
                          seller_name, seller_gstin, seller_address, seller_state_code, sac_code, related_receipt_id)
    values (p_payment_id, 'credit-note', v_number, v_fy, v_seq, v_today, v_rec.student_id, v_rec.student_name,
            'Refund of ' || v_rec.number || ': ' || v_rec.description,
            v_rec.total, v_rec.taxable, v_rec.gst_rate, v_rec.cgst, v_rec.sgst, v_rec.igst, v_rec.place_of_supply,
            v_rec.seller_name, v_rec.seller_gstin, v_rec.seller_address, v_rec.seller_state_code, v_rec.sac_code, v_rec.id);

    return query select 'ok'::text, v_number;
end;
$$;

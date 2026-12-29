-- Issues the document for a paid payment, once. Asking again for the same payment returns the document that exists.
--
-- The document type follows the institute: a "tax-invoice" when it is registered for GST, a plain "receipt" when it is not.
-- Amounts are GST included. For a registered institute the total is split into taxable value and tax at the institute's rate:
--   same state as the place of supply (the student's state; the institute's own state when the student has none):
--     half central (cgst) and half state (sgst), each rounded down to the paisa; the paisa that is left stays in the taxable value
--   different state: all integrated (igst)
-- The number is gapless for each institute, document type and financial year (April to March, by the day of payment):
--   R/2627/000001 (receipt), INV/2627/000001 (tax invoice), CN/2627/000001 (credit note)
-- The counter row is locked until the end of the transaction, so a failed payment never leaves a hole.
select app_drop_routine('fn_receipts_issue');

create function fn_receipts_issue(p_tenant_id uuid, p_payment_id uuid)
returns table (receipt_id uuid, receipt_number text)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_pay payments%rowtype;
    v_t tenants%rowtype;
    v_student_name text;
    v_student_state char(2);
    v_doc text;
    v_fy integer;
    v_seq integer;
    v_prefix text;
    v_rate numeric := 0;
    v_taxable numeric;
    v_tax numeric := 0;
    v_half numeric := 0;
    v_igst numeric := 0;
    v_place char(2);
    v_desc text;
    v_id uuid := gen_random_uuid();
    v_number text;
begin
    select * into v_pay from payments p where p.id = p_payment_id and p.tenant_id = p_tenant_id;
    if not found or v_pay.status not in ('paid', 'refunded') then
        return;
    end if;

    select r.id, r.number into receipt_id, receipt_number
    from receipts r where r.payment_id = p_payment_id and r.doc_type <> 'credit-note';
    if found then
        return next;
        return;
    end if;

    select * into v_t from tenants t where t.id = p_tenant_id;
    select u.full_name, sp.state_code into v_student_name, v_student_state
    from users u left join student_profiles sp on sp.user_id = u.id
    where u.id = v_pay.student_id;

    v_doc := case when v_t.gst_registered then 'tax-invoice' else 'receipt' end;
    v_prefix := case v_doc when 'tax-invoice' then 'INV' else 'R' end;
    v_place := coalesce(v_student_state, v_t.state_code);

    if v_t.gst_registered and v_t.gst_rate > 0 then
        v_rate := v_t.gst_rate;
        v_taxable := round(v_pay.amount * 100 / (100 + v_rate), 2);
        v_tax := v_pay.amount - v_taxable;
        if v_place = v_t.state_code then
            v_half := trunc(v_tax / 2, 2);
            v_taxable := v_pay.amount - 2 * v_half;
        else
            v_igst := v_tax;
        end if;
    else
        v_taxable := v_pay.amount;
    end if;

    select case v_pay.kind
               when 'series' then 'Test series: ' || (select s.name from test_series s where s.id = v_pay.series_id)
               else 'Course fee instalment' end
    into v_desc;

    v_fy := extract(year from v_pay.paid_on)::integer - case when extract(month from v_pay.paid_on) < 4 then 1 else 0 end;

    insert into receipt_counters (tenant_id, doc_type, fy, last_seq)
    values (p_tenant_id, v_doc, v_fy, 0)
    on conflict (tenant_id, doc_type, fy) do nothing;

    update receipt_counters c
    set last_seq = c.last_seq + 1
    where c.tenant_id = p_tenant_id and c.doc_type = v_doc and c.fy = v_fy
    returning c.last_seq into v_seq;

    v_number := v_prefix || '/' || lpad((v_fy % 100)::text, 2, '0') || lpad(((v_fy + 1) % 100)::text, 2, '0') || '/' || lpad(v_seq::text, 6, '0');

    insert into receipts (id, tenant_id, payment_id, doc_type, number, fy, seq, issued_on, student_id, student_name, description,
                          total, taxable, gst_rate, cgst, sgst, igst, place_of_supply,
                          seller_name, seller_gstin, seller_address, seller_state_code, sac_code)
    values (v_id, p_tenant_id, p_payment_id, v_doc, v_number, v_fy, v_seq, v_pay.paid_on, v_pay.student_id, v_student_name, v_desc,
            v_pay.amount, v_taxable, v_rate, v_half, v_half, v_igst, v_place,
            v_t.legal_name,
            case when v_t.gst_registered then v_t.gstin end,
            concat_ws(', ', v_t.address_line1, nullif(v_t.address_line2, ''), v_t.city, v_t.pincode),
            v_t.state_code, v_t.sac_code);

    receipt_id := v_id;
    receipt_number := v_number;
    return next;
end;
$$;

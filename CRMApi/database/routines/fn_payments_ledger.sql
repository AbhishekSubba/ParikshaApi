-- Every payment that came in (paid or refunded) between two days, with its receipt, for the accounts team and the CSV.
--   p_kind    series | fee, or null
--   p_status  paid | refunded, or null
--   p_search  part of the student's name or of a receipt number
--   p_limit   null returns every row
-- total is the number of rows that match, on every row of the page. Newest first.
select app_drop_routine('fn_payments_ledger');

create function fn_payments_ledger(
    p_tenant_id uuid,
    p_from date,
    p_to date,
    p_kind text,
    p_status text,
    p_search text,
    p_offset integer,
    p_limit integer)
returns table (
    total bigint,
    payment_id uuid,
    receipt_id uuid,
    receipt_number text,
    credit_note_number text,
    student_name text,
    kind text,
    description text,
    amount numeric,
    taxable numeric,
    cgst numeric,
    sgst numeric,
    igst numeric,
    mode text,
    method text,
    reference text,
    status text,
    paid_on date,
    recorded_by text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select count(*) over (), p.id, r.id, r.number, cn.number, u.full_name, p.kind, r.description,
           p.amount, r.taxable, r.cgst, r.sgst, r.igst, p.mode, p.method, p.reference, p.status, p.paid_on,
           coalesce(rb.full_name, 'Online')
    from payments p
    join users u on u.id = p.student_id
    left join receipts r on r.payment_id = p.id and r.doc_type <> 'credit-note'
    left join receipts cn on cn.payment_id = p.id and cn.doc_type = 'credit-note'
    left join users rb on rb.id = p.recorded_by
    where p.tenant_id = p_tenant_id
      and p.status in ('paid', 'refunded')
      and p.paid_on between p_from and p_to
      and (p_kind is null or p.kind = p_kind)
      and (p_status is null or p.status = p_status)
      and (nullif(btrim(p_search), '') is null
           or position(lower(btrim(p_search)) in lower(u.full_name)) > 0
           or position(lower(btrim(p_search)) in lower(coalesce(r.number, ''))) > 0)
    order by p.paid_on desc, r.number desc nulls last, p.id
    offset greatest(coalesce(p_offset, 0), 0) limit p_limit;
end;
$$;

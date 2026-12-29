-- The GST summary an accountant files from: for each month and document type, how many documents and the sums
-- of taxable value, central, state and integrated tax, and the total. Credit notes are a document type of their own;
-- the caller takes them off the invoices. Months are by the day the document was issued (India time).
select app_drop_routine('fn_receipts_gst_summary');

create function fn_receipts_gst_summary(p_tenant_id uuid, p_from date, p_to date)
returns table (
    month text,
    doc_type text,
    documents integer,
    taxable numeric,
    cgst numeric,
    sgst numeric,
    igst numeric,
    total numeric)
language sql
stable
as $$
    select to_char(r.issued_on, 'YYYY-MM'), r.doc_type, count(*)::integer,
           sum(r.taxable), sum(r.cgst), sum(r.sgst), sum(r.igst), sum(r.total)
    from receipts r
    where r.tenant_id = p_tenant_id and r.issued_on between p_from and p_to
    group by 1, 2
    order by 1, 2
$$;

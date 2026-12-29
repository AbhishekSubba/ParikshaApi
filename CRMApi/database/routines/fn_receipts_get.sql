-- One receipt, tax invoice or credit note with everything printed on it. Pass p_student_id to read it as that student:
-- the document must be theirs. No row when it is not found.
select app_drop_routine('fn_receipts_get');

create function fn_receipts_get(p_tenant_id uuid, p_id uuid, p_student_id uuid)
returns table (
    id uuid,
    payment_id uuid,
    doc_type text,
    number text,
    issued_on date,
    student_id uuid,
    student_name text,
    description text,
    total numeric,
    taxable numeric,
    gst_rate numeric,
    cgst numeric,
    sgst numeric,
    igst numeric,
    place_of_supply text,
    seller_name text,
    seller_gstin text,
    seller_address text,
    seller_state_code text,
    sac_code text,
    mode text,
    method text,
    reference text,
    related_number text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select r.id, r.payment_id, r.doc_type, r.number, r.issued_on, r.student_id, r.student_name, r.description,
           r.total, r.taxable, r.gst_rate, r.cgst, r.sgst, r.igst, r.place_of_supply::text,
           r.seller_name, r.seller_gstin, r.seller_address, r.seller_state_code::text, r.sac_code,
           p.mode, p.method, p.reference,
           (select x.number from receipts x where x.id = r.related_receipt_id)
    from receipts r
    join payments p on p.id = r.payment_id
    where r.tenant_id = p_tenant_id
      and r.id = p_id
      and (p_student_id is null or r.student_id = p_student_id);
end;
$$;

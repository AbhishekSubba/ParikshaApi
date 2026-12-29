-- Every live lead that matches the filters, for the board and the table. Not paged: the board needs them all.
--   p_search   part of the name (any case), or null
--   p_digits   digits to find inside the phone number (at least three), or null
--   p_family   jee | neet | upsc | ssc | banking, or null
-- next_follow_up_at is the nearest open follow-up, and only while the lead is open (new to negotiation).
select app_drop_routine('fn_leads_list');

create function fn_leads_list(
    p_tenant_id uuid,
    p_search text,
    p_digits text,
    p_counsellor_id uuid,
    p_family text,
    p_source text)
returns table (
    id uuid,
    name text,
    phone text,
    exam_code text,
    family text,
    target_year integer,
    level text,
    source text,
    stage text,
    course_fee numeric,
    scholarship_percent numeric,
    admission_payment numeric,
    instalment_count integer,
    counsellor_id uuid,
    counsellor_name text,
    next_follow_up_at timestamptz,
    created_at timestamptz,
    lost_reason text,
    lost_note text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select l.id, l.name, l.phone, e.code, e.family, l.target_year::integer, l.level, l.source, l.stage,
           l.course_fee, l.scholarship_percent, l.admission_payment, l.instalment_count::integer,
           l.counsellor_id, c.full_name,
           case when l.stage in ('new', 'contacted', 'demo-booked', 'negotiation')
                then (select min(f.due_at) from follow_ups f where f.lead_id = l.id and not f.done) end,
           l.created_at, l.lost_reason, l.lost_note
    from leads l
    join exams e on e.id = l.exam_id
    join users c on c.id = l.counsellor_id
    where l.tenant_id = p_tenant_id
      and l.deleted_at is null
      and (p_counsellor_id is null or l.counsellor_id = p_counsellor_id)
      and (p_family is null or e.family = p_family)
      and (p_source is null or l.source = p_source)
      and ((nullif(btrim(p_search), '') is null and nullif(p_digits, '') is null)
           or (nullif(btrim(p_search), '') is not null and position(lower(btrim(p_search)) in lower(l.name)) > 0)
           or (nullif(p_digits, '') is not null and position(p_digits in l.phone) > 0))
    order by l.created_at desc, l.id;
end;
$$;

-- One lead with everything the lead page shows. No row when the lead is not found.
select app_drop_routine('fn_leads_get');

create function fn_leads_get(p_tenant_id uuid, p_id uuid)
returns table (
    id uuid,
    name text,
    phone text,
    email text,
    city text,
    parent_name text,
    preferred_batch text,
    referred_by text,
    whatsapp_opt_in boolean,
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
    lost_note text,
    admitted_student_id uuid)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select l.id, l.name, l.phone, l.email, l.city, l.parent_name, l.preferred_batch, l.referred_by, l.whatsapp_opt_in,
           e.code, e.family, l.target_year::integer, l.level, l.source, l.stage,
           l.course_fee, l.scholarship_percent, l.admission_payment, l.instalment_count::integer,
           l.counsellor_id, c.full_name,
           case when l.stage in ('new', 'contacted', 'demo-booked', 'negotiation')
                then (select min(f.due_at) from follow_ups f where f.lead_id = l.id and not f.done) end,
           l.created_at, l.lost_reason, l.lost_note, l.admitted_student_id
    from leads l
    join exams e on e.id = l.exam_id
    join users c on c.id = l.counsellor_id
    where l.tenant_id = p_tenant_id and l.id = p_id and l.deleted_at is null;
end;
$$;

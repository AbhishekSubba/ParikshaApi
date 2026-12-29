-- Follow-ups with the lead they belong to. Four ways to ask, all for one institute:
--   p_id          one follow-up (nothing else matters)
--   p_lead_id     the open follow-up of a lead that is due first (p_open_only true)
--   p_from, p_to  every follow-up due between two moments, done or not (a week)
--   p_due_before  the open ones due before this moment, whatever week they fall in
-- p_counsellor_id limits the answer to one counsellor. A lead that is admitted or lost keeps only its done follow-ups.
-- Oldest first.
select app_drop_routine('fn_follow_ups_list');

create function fn_follow_ups_list(
    p_tenant_id uuid,
    p_id uuid,
    p_lead_id uuid,
    p_open_only boolean,
    p_from timestamptz,
    p_to timestamptz,
    p_due_before timestamptz,
    p_counsellor_id uuid)
returns table (
    id uuid,
    lead_id uuid,
    lead_name text,
    exam_code text,
    family text,
    target_year integer,
    level text,
    kind text,
    due_at timestamptz,
    note text,
    done boolean,
    done_at timestamptz,
    counsellor_id uuid,
    counsellor_name text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select f.id, f.lead_id, l.name, e.code, e.family, l.target_year::integer, l.level, f.kind, f.due_at, f.note,
           f.done, f.done_at, l.counsellor_id, c.full_name
    from follow_ups f
    join leads l on l.id = f.lead_id and l.deleted_at is null
    join exams e on e.id = l.exam_id
    join users c on c.id = l.counsellor_id
    where f.tenant_id = p_tenant_id
      and (p_id is null or f.id = p_id)
      and (p_lead_id is null or f.lead_id = p_lead_id)
      and (p_counsellor_id is null or l.counsellor_id = p_counsellor_id)
      and (not coalesce(p_open_only, false) or not f.done)
      and (p_from is null or f.due_at >= p_from)
      and (p_to is null or f.due_at < p_to)
      and (p_due_before is null or (not f.done and f.due_at < p_due_before))
      and (f.done or l.stage in ('new', 'contacted', 'demo-booked', 'negotiation'))
    order by f.due_at, f.id;
end;
$$;

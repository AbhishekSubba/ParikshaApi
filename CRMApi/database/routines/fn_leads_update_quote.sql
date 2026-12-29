-- Changes the fee quote of a lead and writes "quote-updated" with what the family would pay. Returns:
--   ok | not_found | already_admitted (the fee plan has taken over)
select app_drop_routine('fn_leads_update_quote');

create function fn_leads_update_quote(
    p_tenant_id uuid,
    p_lead_id uuid,
    p_actor_id uuid,
    p_actor_name text,
    p_course_fee numeric,
    p_scholarship_percent numeric,
    p_admission_payment numeric,
    p_instalment_count integer,
    p_payable numeric)
returns text
language plpgsql
as $$
#variable_conflict use_column
declare
    v_stage text;
begin
    select l.stage into v_stage
    from leads l where l.id = p_lead_id and l.tenant_id = p_tenant_id and l.deleted_at is null
    for update;

    if not found then
        return 'not_found';
    end if;
    if v_stage = 'admitted' then
        return 'already_admitted';
    end if;

    update leads l
    set course_fee = p_course_fee,
        scholarship_percent = p_scholarship_percent,
        admission_payment = p_admission_payment,
        instalment_count = p_instalment_count
    where l.id = p_lead_id;

    insert into lead_events (tenant_id, lead_id, code, params, by_user_id, by_name)
    values (p_tenant_id, p_lead_id, 'quote-updated', jsonb_build_object('payable', p_payable), p_actor_id, p_actor_name);

    return 'ok';
end;
$$;

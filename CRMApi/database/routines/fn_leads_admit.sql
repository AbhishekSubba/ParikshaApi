-- Admits a lead: the student gets an account that signs in with the lead's Gmail, joins the batch (when one is given),
-- and gets a fee plan from the quote. p_schedule is the plan: [{"no":1,"amount":30000,"due_on":"2026-12-05"}, ...]; the
-- parts must add up to the fee after the scholarship. Returns one row:
--   ok (student_id is set) | not_found | already_admitted | no_email | email_taken (the Gmail belongs to another institute
--   or to staff) | has_plan (that student already has a fee plan) | schedule_mismatch | batch_not_found | batch_full
-- Nothing is saved unless the answer is ok.
select app_drop_routine('fn_leads_admit');

create function fn_leads_admit(
    p_tenant_id uuid,
    p_lead_id uuid,
    p_actor_id uuid,
    p_actor_name text,
    p_student_id uuid,
    p_batch_id uuid,
    p_schedule jsonb)
returns table (code text, student_id uuid)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_lead leads%rowtype;
    v_user_id uuid;
    v_user_tenant uuid;
    v_user_role text;
    v_student uuid;
    v_seats integer;
    v_member boolean := false;
    v_payable numeric;
    v_plan uuid := gen_random_uuid();
begin
    select * into v_lead
    from leads l where l.id = p_lead_id and l.tenant_id = p_tenant_id and l.deleted_at is null
    for update;

    if not found then
        return query select 'not_found'::text, null::uuid;
        return;
    end if;
    if v_lead.stage = 'admitted' then
        return query select 'already_admitted'::text, v_lead.admitted_student_id;
        return;
    end if;
    if v_lead.email_key is null then
        return query select 'no_email'::text, null::uuid;
        return;
    end if;

    v_payable := round(v_lead.course_fee * (100 - v_lead.scholarship_percent) / 100, 0);
    if coalesce((select sum((i ->> 'amount')::numeric) from jsonb_array_elements(coalesce(p_schedule, '[]'::jsonb)) i), 0) <> v_payable
       or jsonb_array_length(coalesce(p_schedule, '[]'::jsonb)) = 0 then
        return query select 'schedule_mismatch'::text, null::uuid;
        return;
    end if;

    select u.id, u.tenant_id, u.role into v_user_id, v_user_tenant, v_user_role
    from users u where u.email_key = v_lead.email_key and u.deleted_at is null;

    if v_user_id is not null then
        if v_user_tenant is distinct from p_tenant_id or v_user_role <> 'Student' then
            return query select 'email_taken'::text, null::uuid;
            return;
        end if;
        v_student := v_user_id;
        if exists (select 1 from fee_plans fp where fp.student_id = v_student and fp.status = 'active' and fp.deleted_at is null) then
            return query select 'has_plan'::text, null::uuid;
            return;
        end if;
    else
        v_student := p_student_id;
    end if;

    if p_batch_id is not null then
        select b.seats into v_seats
        from batches b where b.id = p_batch_id and b.tenant_id = p_tenant_id and b.deleted_at is null
        for update;

        if not found then
            return query select 'batch_not_found'::text, null::uuid;
            return;
        end if;

        v_member := exists (select 1 from batch_students m where m.batch_id = p_batch_id and m.student_id = v_student and m.left_on is null);
        if not v_member and (select count(*) from batch_students m where m.batch_id = p_batch_id and m.left_on is null) >= v_seats then
            return query select 'batch_full'::text, null::uuid;
            return;
        end if;
    end if;

    if v_user_id is null then
        -- Another institute's account is invisible from here, so the unique index on the Gmail is what finds it.
        begin
            perform fn_students_create(p_tenant_id, v_student, v_lead.email, v_lead.email_key, v_lead.name, v_lead.phone, nullif(v_lead.city, ''));
        exception
            when unique_violation then
                return query select 'email_taken'::text, null::uuid;
                return;
        end;
    end if;

    update student_profiles sp
    set target_exam_id = v_lead.exam_id,
        target_year = v_lead.target_year,
        level = v_lead.level,
        guardian_name = coalesce(v_lead.parent_name, sp.guardian_name),
        lead_id = v_lead.id
    where sp.user_id = v_student;

    if p_batch_id is not null and not v_member then
        perform fn_batches_add_students(p_tenant_id, p_actor_id, p_batch_id, array[v_student]);
    end if;

    insert into fee_plans (id, tenant_id, student_id, batch_id, lead_id, course_fee, scholarship_percent, total_fee, created_by)
    values (v_plan, p_tenant_id, v_student, p_batch_id, v_lead.id, v_lead.course_fee, v_lead.scholarship_percent, v_payable, p_actor_id);

    insert into fee_instalments (tenant_id, plan_id, no, amount, due_on)
    select p_tenant_id, v_plan, (i ->> 'no')::smallint, (i ->> 'amount')::numeric, (i ->> 'due_on')::date
    from jsonb_array_elements(p_schedule) i;

    update leads l
    set stage = 'admitted', lost_reason = null, lost_note = null, admitted_student_id = v_student, admitted_at = now()
    where l.id = v_lead.id;

    insert into lead_events (tenant_id, lead_id, code, params, by_user_id, by_name)
    values (p_tenant_id, v_lead.id, 'stage-changed', jsonb_build_object('from', v_lead.stage, 'to', 'admitted'), p_actor_id, p_actor_name);

    return query select 'ok'::text, v_student;
end;
$$;

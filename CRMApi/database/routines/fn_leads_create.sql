-- Adds a lead, writes "created" on its timeline and, when a time is given, books a first call. Returns one row:
--   ok | duplicate_phone (other_name is the lead that has the number) | unknown_exam | counsellor_not_found
select app_drop_routine('fn_leads_create');

create function fn_leads_create(
    p_tenant_id uuid,
    p_id uuid,
    p_actor_id uuid,
    p_actor_name text,
    p_name text,
    p_phone text,
    p_email text,
    p_email_key text,
    p_city text,
    p_parent_name text,
    p_exam_code text,
    p_target_year integer,
    p_level text,
    p_source text,
    p_referred_by text,
    p_preferred_batch text,
    p_counsellor_id uuid,
    p_course_fee numeric,
    p_admission_payment numeric,
    p_instalment_count integer,
    p_whatsapp_opt_in boolean,
    p_follow_up_at timestamptz)
returns table (code text, other_name text)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_exam uuid;
    v_other text;
begin
    select e.id into v_exam from exams e where e.code = p_exam_code;
    if v_exam is null then
        return query select 'unknown_exam'::text, null::text;
        return;
    end if;

    if not exists (select 1 from users u
                   where u.id = p_counsellor_id and u.tenant_id = p_tenant_id and u.deleted_at is null
                     and u.role in ('Counsellor', 'InstituteAdmin')) then
        return query select 'counsellor_not_found'::text, null::text;
        return;
    end if;

    select l.name into v_other
    from leads l where l.tenant_id = p_tenant_id and l.phone = p_phone and l.deleted_at is null;
    if found then
        return query select 'duplicate_phone'::text, v_other;
        return;
    end if;

    insert into leads (id, tenant_id, name, phone, email, email_key, city, parent_name, exam_id, target_year, level,
                       source, referred_by, preferred_batch, counsellor_id, whatsapp_opt_in,
                       course_fee, admission_payment, instalment_count, created_by)
    values (p_id, p_tenant_id, p_name, p_phone, p_email, p_email_key, coalesce(p_city, ''), p_parent_name, v_exam, p_target_year, p_level,
            p_source, nullif(p_referred_by, ''), nullif(p_preferred_batch, ''), p_counsellor_id, coalesce(p_whatsapp_opt_in, false),
            p_course_fee, p_admission_payment, p_instalment_count, p_actor_id);

    insert into lead_events (tenant_id, lead_id, code, params, by_user_id, by_name)
    values (p_tenant_id, p_id, 'created',
            jsonb_strip_nulls(jsonb_build_object('source', p_source, 'referredBy', nullif(p_referred_by, ''))),
            p_actor_id, p_actor_name);

    if p_follow_up_at is not null then
        insert into follow_ups (tenant_id, lead_id, counsellor_id, kind, due_at, note, created_by)
        values (p_tenant_id, p_id, p_counsellor_id, 'call', p_follow_up_at, '', p_actor_id);

        insert into lead_events (tenant_id, lead_id, code, params, by_user_id, by_name)
        values (p_tenant_id, p_id, 'follow-up-scheduled',
                jsonb_build_object('kind', 'call', 'at', to_char(p_follow_up_at at time zone 'UTC', 'YYYY-MM-DD"T"HH24:MI:SS"Z"')),
                p_actor_id, p_actor_name);
    end if;

    return query select 'ok'::text, null::text;
exception
    when unique_violation then
        -- Two people added the same number at the same moment.
        return query select 'duplicate_phone'::text, (select l.name from leads l
                                                       where l.tenant_id = p_tenant_id and l.phone = p_phone and l.deleted_at is null);
end;
$$;

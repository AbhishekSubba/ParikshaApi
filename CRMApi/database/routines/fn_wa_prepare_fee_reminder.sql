-- Gets a fee reminder to one student ready: the first open instalment, the student's agreement, the "fee-reminder" template
-- filled with the student's details.
-- code: ok | STUDENT_NOT_FOUND (no fee plan) | NOTHING_DUE (every instalment is paid) | NO_CONSENT (the student switched
-- WhatsApp reminders off) | NO_PHONE | TEMPLATE_NOT_APPROVED | DETAILS_MISSING (missing says which). Nothing is written.
select app_drop_routine('fn_wa_prepare_fee_reminder');

create function fn_wa_prepare_fee_reminder(p_tenant_id uuid, p_student_id uuid)
returns table (
    code text,
    template_id uuid,
    template_name text,
    provider_template_id text,
    recipient_name text,
    to_phone text,
    body text,
    variables text,
    missing text[])
language plpgsql
as $$
#variable_conflict use_column
declare
    v_student record;
    v_template record;
    v_open boolean;
    v_values jsonb;
    v_missing text[];
begin
    perform fn_wa_ensure_default_templates(p_tenant_id);

    select u.full_name, fn_wa_phone(u.phone) as phone, coalesce(sp.whatsapp_reminders, true) as opted_in
    into v_student
    from users u
    left join student_profiles sp on sp.user_id = u.id
    where u.id = p_student_id and u.tenant_id = p_tenant_id and u.role = 'Student' and u.deleted_at is null
      and exists (select 1 from fee_plans fp
                  where fp.student_id = u.id and fp.tenant_id = p_tenant_id and fp.status = 'active' and fp.deleted_at is null);

    if not found then
        return query select 'STUDENT_NOT_FOUND'::text, null::uuid, null::text, null::text, null::text, null::text, null::text, null::text, null::text[];
        return;
    end if;

    select exists (select 1
                   from fee_plans fp
                   join fee_instalments i on i.plan_id = fp.id
                   where fp.student_id = p_student_id and fp.tenant_id = p_tenant_id and fp.status = 'active'
                     and fp.deleted_at is null and i.paid_amount < i.amount)
    into v_open;

    if not v_open then
        return query select 'NOTHING_DUE'::text, null::uuid, null::text, null::text, v_student.full_name, null::text, null::text, null::text, null::text[];
        return;
    end if;

    if not v_student.opted_in then
        return query select 'NO_CONSENT'::text, null::uuid, null::text, null::text, v_student.full_name, null::text, null::text, null::text, null::text[];
        return;
    end if;

    if v_student.phone is null then
        return query select 'NO_PHONE'::text, null::uuid, null::text, null::text, v_student.full_name, null::text, null::text, null::text, null::text[];
        return;
    end if;

    select t.id, t.name, t.body, t.variables, t.status, t.provider_template_id into v_template
    from whatsapp_templates t
    where t.tenant_id = p_tenant_id and t.purpose = 'fee-reminder' and t.deleted_at is null;

    if not found or v_template.status <> 'approved' then
        return query select 'TEMPLATE_NOT_APPROVED'::text, v_template.id, v_template.name, null::text, v_student.full_name, null::text, null::text, null::text, null::text[];
        return;
    end if;

    v_values := fn_wa_student_values(p_tenant_id, p_student_id);
    v_missing := coalesce(array(select v from unnest(v_template.variables) as v where not (v_values ? v)), '{}'::text[]);

    if cardinality(v_missing) > 0 then
        return query select 'DETAILS_MISSING'::text, v_template.id, v_template.name, null::text, v_student.full_name, null::text, null::text, null::text, v_missing;
        return;
    end if;

    return query select 'ok'::text, v_template.id, v_template.name, v_template.provider_template_id, v_student.full_name, v_student.phone,
                        fn_wa_fill(v_template.body, v_values), v_values::text, '{}'::text[];
end;
$$;

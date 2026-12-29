-- Saves the checked rows of a lead sheet and closes the job, in one transaction: every row or none.
-- p_rows is a json array: {id, name, phone, email, email_key, city, parent_name, exam_code, target_year, level, source,
--   referred_by, preferred_batch, counsellor_id, course_fee, admission_payment, instalment_count, whatsapp_opt_in}.
-- Each lead gets a "created" line on its timeline. Returns how many leads were saved, or -2 when one of the phone numbers
-- is already on a lead (nothing is saved then).
select app_drop_routine('fn_import_leads_commit');

create function fn_import_leads_commit(p_tenant_id uuid, p_actor_id uuid, p_actor_name text, p_job_id uuid, p_rows jsonb)
returns integer
language plpgsql
as $$
#variable_conflict use_column
declare
    v_count integer;
begin
    if exists (select 1
               from jsonb_to_recordset(coalesce(p_rows, '[]'::jsonb)) as r(phone text)
               join leads l on l.phone = r.phone and l.tenant_id = p_tenant_id and l.deleted_at is null) then
        return -2;
    end if;

    insert into leads (id, tenant_id, name, phone, email, email_key, city, parent_name, exam_id, target_year, level, source,
                       referred_by, preferred_batch, counsellor_id, whatsapp_opt_in, course_fee, admission_payment,
                       instalment_count, created_by)
    select r.id, p_tenant_id, r.name, r.phone, nullif(r.email, ''), nullif(r.email_key, ''), coalesce(r.city, ''),
           nullif(r.parent_name, ''), e.id, r.target_year, r.level, r.source, nullif(r.referred_by, ''),
           nullif(r.preferred_batch, ''), r.counsellor_id, coalesce(r.whatsapp_opt_in, false), r.course_fee,
           r.admission_payment, r.instalment_count, p_actor_id
    from jsonb_to_recordset(coalesce(p_rows, '[]'::jsonb)) as r(
        id uuid, name text, phone text, email text, email_key text, city text, parent_name text, exam_code text,
        target_year integer, level text, source text, referred_by text, preferred_batch text, counsellor_id uuid,
        whatsapp_opt_in boolean, course_fee numeric, admission_payment numeric, instalment_count integer)
    join exams e on e.code = r.exam_code;

    get diagnostics v_count = row_count;

    insert into lead_events (tenant_id, lead_id, code, params, by_user_id, by_name)
    select p_tenant_id, r.id, 'created',
           jsonb_strip_nulls(jsonb_build_object('source', r.source, 'referredBy', nullif(r.referred_by, ''))),
           p_actor_id, p_actor_name
    from jsonb_to_recordset(coalesce(p_rows, '[]'::jsonb)) as r(id uuid, source text, referred_by text);

    update import_jobs j
    set status = 'completed', imported_rows = v_count, file_content = null, completed_at = now()
    where j.id = p_job_id and j.tenant_id = p_tenant_id and j.status = 'processing';

    return v_count;
end;
$$;

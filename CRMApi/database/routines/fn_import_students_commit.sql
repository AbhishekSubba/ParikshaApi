-- Saves the checked rows of a student sheet and closes the job, in one transaction: every row or none.
-- p_rows is a json array: {id, email, email_key, name, phone, city, batch_id}. A student with a batch joins it
-- (and gets the batch's test series). Returns how many students were saved, or
--   -1 a batch has no room for its new students
--   -2 one of the Gmail addresses is already an account
-- and in those cases nothing is saved and the job stays as it was.
select app_drop_routine('fn_import_students_commit');

create function fn_import_students_commit(p_tenant_id uuid, p_actor_id uuid, p_job_id uuid, p_rows jsonb)
returns integer
language plpgsql
as $$
#variable_conflict use_column
declare
    v_count integer;
    v_batch record;
begin
    if exists (select 1
               from jsonb_to_recordset(coalesce(p_rows, '[]'::jsonb)) as r(email_key text)
               join users u on u.email_key = r.email_key and u.deleted_at is null) then
        return -2;
    end if;

    for v_batch in
        select b.id, b.seats, count(r.id) as incoming
        from jsonb_to_recordset(coalesce(p_rows, '[]'::jsonb)) as r(id uuid, batch_id uuid)
        join batches b on b.id = r.batch_id and b.tenant_id = p_tenant_id and b.deleted_at is null
        group by b.id, b.seats
        order by b.id
    loop
        perform 1 from batches b where b.id = v_batch.id for update;
        if (select count(*) from batch_students m where m.batch_id = v_batch.id and m.left_on is null) + v_batch.incoming > v_batch.seats then
            return -1;
        end if;
    end loop;

    insert into users (id, tenant_id, email, email_key, full_name, phone, role, status)
    select r.id, p_tenant_id, r.email, r.email_key, r.name, nullif(r.phone, ''), 'Student', 'invited'
    from jsonb_to_recordset(coalesce(p_rows, '[]'::jsonb)) as r(id uuid, email text, email_key text, name text, phone text);

    get diagnostics v_count = row_count;

    insert into student_profiles (user_id, tenant_id, city)
    select r.id, p_tenant_id, nullif(r.city, '')
    from jsonb_to_recordset(coalesce(p_rows, '[]'::jsonb)) as r(id uuid, city text);

    for v_batch in
        select r.batch_id, array_agg(r.id) as ids
        from jsonb_to_recordset(coalesce(p_rows, '[]'::jsonb)) as r(id uuid, batch_id uuid)
        where r.batch_id is not null
        group by r.batch_id
    loop
        perform fn_batches_add_students(p_tenant_id, p_actor_id, v_batch.batch_id, v_batch.ids);
    end loop;

    update import_jobs j
    set status = 'completed', imported_rows = v_count, file_content = null, completed_at = now()
    where j.id = p_job_id and j.tenant_id = p_tenant_id and j.status = 'processing';

    return v_count;
end;
$$;

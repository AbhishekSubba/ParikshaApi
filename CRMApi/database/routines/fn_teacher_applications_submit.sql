-- Hands in an application with its document, in one transaction. The person becomes an Applicant, who can do nothing until someone decides.
-- Returns ok | not_allowed (only a student can apply) | already_pending
select app_drop_routine('fn_teacher_applications_submit');

create function fn_teacher_applications_submit(
    p_tenant_id uuid,
    p_user_id uuid,
    p_id uuid,
    p_qualification text,
    p_subjects_text text,
    p_experience text,
    p_phone text,
    p_file_name text,
    p_content_type text,
    p_content bytea)
returns text
language plpgsql
as $$
declare
    v_role text;
begin
    select u.role into v_role from users u
    where u.id = p_user_id and u.tenant_id = p_tenant_id and u.deleted_at is null
    for update;

    if v_role = 'Applicant' then
        return 'already_pending';
    end if;
    if v_role is distinct from 'Student' then
        return 'not_allowed';
    end if;

    insert into teacher_applications (id, tenant_id, user_id, qualification, subjects_text, experience, phone)
    values (p_id, p_tenant_id, p_user_id, btrim(p_qualification), btrim(p_subjects_text), coalesce(btrim(p_experience), ''), p_phone);

    insert into teacher_documents (application_id, tenant_id, file_name, content_type, content)
    values (p_id, p_tenant_id, p_file_name, p_content_type, p_content);

    update users set role = 'Applicant' where id = p_user_id;
    return 'ok';
end;
$$;

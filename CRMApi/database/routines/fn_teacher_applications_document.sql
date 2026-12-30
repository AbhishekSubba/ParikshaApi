-- The document of one application. Only the service for Admins calls it. No row for an unknown application.
select app_drop_routine('fn_teacher_applications_document');

create function fn_teacher_applications_document(p_tenant_id uuid, p_id uuid)
returns table (file_name text, content_type text, content bytea)
language sql
stable
as $$
    select f.file_name, f.content_type, f.content
    from teacher_documents f
    join teacher_applications a on a.id = f.application_id
    where a.id = p_id and a.tenant_id = p_tenant_id and f.tenant_id = p_tenant_id and a.deleted_at is null
$$;

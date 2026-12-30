-- Applications for the staff page, the waiting ones oldest first, decided ones newest first. p_status null lists all. It says which document
-- there is, never what is in it. Applications of deleted people are left out.
select app_drop_routine('fn_teacher_applications_list');

create function fn_teacher_applications_list(p_tenant_id uuid, p_status text)
returns table (
    id uuid,
    user_id uuid,
    full_name text,
    email text,
    qualification text,
    subjects_text text,
    experience text,
    phone text,
    status text,
    decision_note text,
    decided_by_name text,
    created_at timestamptz,
    decided_at timestamptz,
    file_name text,
    content_type text,
    file_size integer)
language sql
stable
as $$
    select a.id, a.user_id, u.full_name, u.email, a.qualification, a.subjects_text, a.experience, a.phone, a.status, a.decision_note,
           coalesce(d.full_name, ''), a.created_at, a.decided_at, f.file_name, f.content_type, octet_length(f.content)
    from teacher_applications a
    join users u on u.id = a.user_id and u.deleted_at is null
    join teacher_documents f on f.application_id = a.id
    left join users d on d.id = a.decided_by
    where a.tenant_id = p_tenant_id
      and a.deleted_at is null
      and (p_status is null or a.status = p_status)
    order by (a.status = 'pending') desc,
             case when a.status = 'pending' then a.created_at end asc,
             a.decided_at desc, a.id
    limit 200
$$;

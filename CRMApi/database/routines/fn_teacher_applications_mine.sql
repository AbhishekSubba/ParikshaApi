-- The latest application of one person, for their own page. It does not carry the document. No row when they never applied.
select app_drop_routine('fn_teacher_applications_mine');

create function fn_teacher_applications_mine(p_tenant_id uuid, p_user_id uuid)
returns table (id uuid, qualification text, subjects_text text, status text, decision_note text, created_at timestamptz, decided_at timestamptz)
language sql
stable
as $$
    select a.id, a.qualification, a.subjects_text, a.status, a.decision_note, a.created_at, a.decided_at
    from teacher_applications a
    where a.tenant_id = p_tenant_id and a.user_id = p_user_id and a.deleted_at is null
    order by a.created_at desc, a.id desc
    limit 1
$$;

-- Replaces the subjects a teacher is limited to. With an empty list the teacher can edit nothing until subjects are chosen. Ids that are not
-- subjects of this institute are ignored, and the function returns the subjects that were saved, so the
-- service can tell when some were ignored.
select app_drop_routine('fn_teacher_subjects_replace');

create function fn_teacher_subjects_replace(p_tenant_id uuid, p_teacher_id uuid, p_subject_ids uuid[])
returns table (subject_id uuid, family text, name text)
language plpgsql
as $$
#variable_conflict use_column
begin
    delete from teacher_subjects ts
    where ts.tenant_id = p_tenant_id
      and ts.teacher_id = p_teacher_id;

    insert into teacher_subjects (teacher_id, subject_id, tenant_id)
    select p_teacher_id, s.id, p_tenant_id
    from subjects s
    where s.tenant_id = p_tenant_id
      and s.deleted_at is null
      and s.id = any (coalesce(p_subject_ids, array[]::uuid[]));

    return query select * from fn_teacher_subjects_list(p_tenant_id, p_teacher_id);
end;
$$;

-- The subjects a teacher may edit. An empty list means none: which subjects a teacher works on has to be somebody's decision.
select app_drop_routine('fn_teacher_subjects_allowed');

create function fn_teacher_subjects_allowed(p_tenant_id uuid, p_user_id uuid)
returns uuid[]
language sql
stable
as $$
    select coalesce(array_agg(ts.subject_id order by ts.subject_id), '{}'::uuid[])
    from teacher_subjects ts
    join subjects s on s.id = ts.subject_id and s.deleted_at is null
    where ts.tenant_id = p_tenant_id
      and ts.teacher_id = p_user_id
$$;

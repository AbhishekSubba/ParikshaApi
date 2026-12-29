-- The subjects a teacher is limited to, with their names, for the admin screen.
select app_drop_routine('fn_teacher_subjects_list');

create function fn_teacher_subjects_list(p_tenant_id uuid, p_teacher_id uuid)
returns table (subject_id uuid, family text, name text)
language sql
stable
as $$
    select s.id, s.family, s.name
    from teacher_subjects ts
    join subjects s on s.id = ts.subject_id and s.deleted_at is null
    where ts.tenant_id = p_tenant_id
      and ts.teacher_id = p_teacher_id
    order by array_position(array['jee', 'neet', 'upsc', 'ssc', 'banking'], s.family), s.display_order, lower(s.name)
$$;

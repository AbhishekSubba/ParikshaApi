-- Removes a subject and its topics. Returns false when the subject is not found. Raises PK012
-- (taxonomy_in_use) when a question still uses the subject: move or archive those questions first,
-- because an archived question is still a question.
select app_drop_routine('fn_subjects_remove');

create function fn_subjects_remove(p_tenant_id uuid, p_id uuid)
returns boolean
language plpgsql
as $$
begin
    perform 1 from subjects s
    where s.id = p_id and s.tenant_id = p_tenant_id and s.deleted_at is null
    for update;

    if not found then
        return false;
    end if;

    if exists (select 1 from questions q where q.subject_id = p_id and q.deleted_at is null) then
        raise exception 'taxonomy_in_use' using errcode = 'PK012';
    end if;

    update topics t set deleted_at = now() where t.subject_id = p_id and t.deleted_at is null;
    update subjects s set deleted_at = now() where s.id = p_id;
    delete from teacher_subjects ts where ts.subject_id = p_id;
    return true;
end;
$$;

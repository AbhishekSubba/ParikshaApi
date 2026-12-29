-- Renames a subject. Returns false when the subject is not found. A name that exists in the same exam
-- family raises unique_violation (constraint ux_subjects_name).
select app_drop_routine('fn_subjects_rename');

create function fn_subjects_rename(p_tenant_id uuid, p_id uuid, p_name text)
returns boolean
language plpgsql
as $$
begin
    update subjects s
    set name = btrim(p_name)
    where s.id = p_id
      and s.tenant_id = p_tenant_id
      and s.deleted_at is null;

    return found;
end;
$$;

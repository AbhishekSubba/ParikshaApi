-- Adds a subject to an exam family. A name that exists in that family raises unique_violation
-- (constraint ux_subjects_name).
select app_drop_routine('fn_subjects_create');

create function fn_subjects_create(p_tenant_id uuid, p_id uuid, p_family text, p_name text)
returns table (id uuid, family text, name text)
language plpgsql
as $$
#variable_conflict use_column
begin
    insert into subjects (id, tenant_id, family, name, display_order)
    values (p_id, p_tenant_id, p_family, btrim(p_name),
            coalesce((select max(s.display_order) from subjects s where s.tenant_id = p_tenant_id and s.family = p_family), 0) + 1);

    return query
    select s.id, s.family, s.name from subjects s where s.id = p_id;
end;
$$;

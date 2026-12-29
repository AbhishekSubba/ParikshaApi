-- Adds a topic to a subject. Returns no row when the subject is not found. A name that exists in the
-- subject raises unique_violation (constraint ux_topics_name).
select app_drop_routine('fn_topics_create');

create function fn_topics_create(p_tenant_id uuid, p_id uuid, p_subject_id uuid, p_name text)
returns table (id uuid, subject_id uuid, name text)
language plpgsql
as $$
#variable_conflict use_column
begin
    perform 1 from subjects s
    where s.id = p_subject_id and s.tenant_id = p_tenant_id and s.deleted_at is null;

    if not found then
        return;
    end if;

    insert into topics (id, tenant_id, subject_id, name, display_order)
    values (p_id, p_tenant_id, p_subject_id, btrim(p_name),
            coalesce((select max(t.display_order) from topics t where t.subject_id = p_subject_id), 0) + 1);

    return query
    select t.id, t.subject_id, t.name from topics t where t.id = p_id;
end;
$$;

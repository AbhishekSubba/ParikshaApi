-- Renames a topic. Returns false when the topic is not found. A name that exists in the same subject
-- raises unique_violation (constraint ux_topics_name).
select app_drop_routine('fn_topics_rename');

create function fn_topics_rename(p_tenant_id uuid, p_id uuid, p_name text)
returns boolean
language plpgsql
as $$
begin
    update topics t
    set name = btrim(p_name)
    where t.id = p_id
      and t.tenant_id = p_tenant_id
      and t.deleted_at is null;

    return found;
end;
$$;

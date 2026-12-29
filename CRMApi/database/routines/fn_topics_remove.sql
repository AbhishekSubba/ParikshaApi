-- Removes a topic. Returns false when the topic is not found. Raises PK012 (taxonomy_in_use) when a
-- question still uses it.
select app_drop_routine('fn_topics_remove');

create function fn_topics_remove(p_tenant_id uuid, p_id uuid)
returns boolean
language plpgsql
as $$
begin
    perform 1 from topics t
    where t.id = p_id and t.tenant_id = p_tenant_id and t.deleted_at is null
    for update;

    if not found then
        return false;
    end if;

    if exists (select 1 from questions q where q.topic_id = p_id and q.deleted_at is null) then
        raise exception 'taxonomy_in_use' using errcode = 'PK012';
    end if;

    update topics t set deleted_at = now() where t.id = p_id;
    return true;
end;
$$;

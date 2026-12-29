-- The subject a topic belongs to, so the service can check a teacher's subjects before a topic changes.
-- Returns no row for an unknown topic.
select app_drop_routine('fn_topics_get_subject');

create function fn_topics_get_subject(p_tenant_id uuid, p_id uuid)
returns uuid
language sql
stable
as $$
    select t.subject_id
    from topics t
    where t.id = p_id and t.tenant_id = p_tenant_id and t.deleted_at is null
$$;

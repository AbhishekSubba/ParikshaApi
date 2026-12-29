-- A page of the audit log, newest first.
--   p_tenant_id  the institute. Null lists the platform owner's own actions (the rows without an institute).
--   p_actor_id   one person
--   p_action     starts with this text ("admin-staff" finds admin-staff.create and admin-staff.update)
--   p_entity_type, p_entity_id   the record that was worked on
--   p_from, p_to the time window; p_to is not included
--   p_limit      null returns every row that matches
-- total is the number of rows that match, on every row of the page.
select app_drop_routine('fn_audit_list');

create function fn_audit_list(
    p_tenant_id uuid,
    p_actor_id uuid,
    p_action text,
    p_entity_type text,
    p_entity_id uuid,
    p_from timestamptz,
    p_to timestamptz,
    p_offset integer,
    p_limit integer)
returns table (
    total bigint,
    id uuid,
    created_at timestamptz,
    actor_id uuid,
    actor_name text,
    actor_role text,
    action text,
    entity_type text,
    entity_id uuid,
    method text,
    path text,
    status_code integer,
    ip text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select count(*) over (), a.id, a.created_at, a.actor_id, a.actor_name, a.actor_role, a.action, a.entity_type, a.entity_id,
           a.method, a.path, a.status_code::integer, a.ip
    from audit_logs a
    where ((p_tenant_id is not null and a.tenant_id = p_tenant_id) or (p_tenant_id is null and a.tenant_id is null))
      and (p_actor_id is null or a.actor_id = p_actor_id)
      and (nullif(btrim(p_action), '') is null or a.action like lower(btrim(p_action)) || '%')
      and (nullif(btrim(p_entity_type), '') is null or a.entity_type = lower(btrim(p_entity_type)))
      and (p_entity_id is null or a.entity_id = p_entity_id)
      and (p_from is null or a.created_at >= p_from)
      and (p_to is null or a.created_at < p_to)
    order by a.created_at desc, a.id desc
    offset greatest(coalesce(p_offset, 0), 0)
    limit p_limit;
end
$$;

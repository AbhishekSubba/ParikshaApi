-- Writes one row of the audit log. The name of the person is looked up here, so the API makes one call.
-- p_tenant_id is null for the platform owner's own work. Text that is too long is cut, not refused: a log row must never fail on size.
select app_drop_routine('fn_audit_record');

create function fn_audit_record(
    p_tenant_id uuid,
    p_actor_id uuid,
    p_actor_role text,
    p_action text,
    p_entity_type text,
    p_entity_id uuid,
    p_method text,
    p_path text,
    p_status_code integer,
    p_ip text,
    p_user_agent text)
returns uuid
language plpgsql
as $$
declare
    v_name text;
    v_id uuid := gen_random_uuid();
begin
    select u.full_name into v_name from users u where u.id = p_actor_id;

    insert into audit_logs (id, tenant_id, actor_id, actor_name, actor_role, action, entity_type, entity_id, method, path, status_code, ip, user_agent)
    values (
        v_id,
        p_tenant_id,
        p_actor_id,
        coalesce(left(v_name, 120), 'Unknown'),
        left(p_actor_role, 40),
        left(p_action, 120),
        left(p_entity_type, 80),
        p_entity_id,
        upper(p_method),
        left(p_path, 300),
        p_status_code,
        left(p_ip, 45),
        left(p_user_agent, 200));

    return v_id;
end
$$;

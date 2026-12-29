-- Saves a new template and puts it in review. code: ok | NAME_TAKEN.
-- p_variables are the bracketed words of the body, in order, worked out by the application.
select app_drop_routine('fn_wa_templates_create');

create function fn_wa_templates_create(
    p_tenant_id uuid,
    p_user_id uuid,
    p_name text,
    p_body text,
    p_variables text[])
returns table (code text, id uuid)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_id uuid := gen_random_uuid();
begin
    perform fn_wa_ensure_default_templates(p_tenant_id);

    if exists (select 1 from whatsapp_templates t
               where t.tenant_id = p_tenant_id and t.deleted_at is null and lower(t.name) = lower(btrim(p_name))) then
        return query select 'NAME_TAKEN'::text, null::uuid;
        return;
    end if;

    begin
        insert into whatsapp_templates (id, tenant_id, name, body, variables, status, submitted_on, submitted_at, created_by)
        values (v_id, p_tenant_id, btrim(p_name), btrim(p_body), coalesce(p_variables, '{}'), 'in-review',
                (now() at time zone 'Asia/Kolkata')::date, now(), p_user_id);
    exception when unique_violation then
        return query select 'NAME_TAKEN'::text, null::uuid;
        return;
    end;

    return query select 'ok'::text, v_id;
end;
$$;

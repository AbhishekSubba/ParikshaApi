-- The full phone number of a lead. Every call is written down with the person who asked. Null when the lead is not found.
select app_drop_routine('fn_leads_reveal_phone');

create function fn_leads_reveal_phone(p_tenant_id uuid, p_lead_id uuid, p_user_id uuid)
returns text
language plpgsql
as $$
#variable_conflict use_column
declare
    v_phone text;
begin
    select l.phone into v_phone
    from leads l where l.id = p_lead_id and l.tenant_id = p_tenant_id and l.deleted_at is null;

    if v_phone is null then
        return null;
    end if;

    insert into lead_phone_reveals (tenant_id, lead_id, user_id) values (p_tenant_id, p_lead_id, p_user_id);
    return v_phone;
end;
$$;

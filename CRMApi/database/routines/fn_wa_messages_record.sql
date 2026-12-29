-- Writes down a message that was sent straight away (from a lead's page or the Fees screen), after WhatsApp took it.
-- For a lead it also writes the "whatsapp-sent" line on the lead's timeline in the same step, and returns that line.
-- p_kind: lead | fee-reminder. p_delivered is true when the provider already says it reached the phone.
select app_drop_routine('fn_wa_messages_record');

create function fn_wa_messages_record(
    p_tenant_id uuid,
    p_user_id uuid,
    p_user_name text,
    p_kind text,
    p_template_id uuid,
    p_template_name text,
    p_lead_id uuid,
    p_student_id uuid,
    p_to_phone text,
    p_body text,
    p_variables jsonb,
    p_provider_message_id text,
    p_delivered boolean)
returns table (
    message_id uuid,
    event_id uuid,
    lead_id uuid,
    code text,
    params text,
    body text,
    at timestamptz,
    by_name text)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_message_id uuid := gen_random_uuid();
begin
    insert into whatsapp_messages
        (id, tenant_id, kind, template_id, lead_id, student_id, to_phone, body, variables, status, attempts,
         provider_message_id, sent_at, delivered_at, created_by)
    values
        (v_message_id, p_tenant_id, p_kind, p_template_id,
         case when p_kind = 'lead' then p_lead_id end,
         case when p_kind = 'fee-reminder' then p_student_id end,
         p_to_phone, p_body, coalesce(p_variables, '{}'::jsonb),
         case when p_delivered then 'delivered' else 'sent' end, 1,
         p_provider_message_id, now(), case when p_delivered then now() end, p_user_id);

    update whatsapp_templates t
    set used_count = t.used_count + 1
    where t.id = p_template_id;

    if p_kind = 'lead' then
        return query
        select v_message_id, e.id, e.lead_id, e.code, e.params, e.body, e.at, e.by_name
        from fn_leads_add_event(p_tenant_id, p_lead_id, p_user_id, p_user_name, 'whatsapp-sent',
                                jsonb_build_object('template', p_template_name), p_body) e;
    else
        return query select v_message_id, null::uuid, null::uuid, null::text, null::text, null::text, null::timestamptz, null::text;
    end if;
end;
$$;

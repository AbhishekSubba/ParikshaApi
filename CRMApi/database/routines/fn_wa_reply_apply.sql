-- A message a family wrote back. p_from_phone may carry a country code. The reply is matched to the last message sent to that
-- number and that message is marked "replied". When p_stop is true (the family wrote STOP) the lead and the student are switched
-- off for WhatsApp and any of their messages still waiting are dropped. The same p_provider_event_id is stored once.
-- code: ok | DUPLICATE | INVALID_PHONE.
select app_drop_routine('fn_wa_reply_apply');

create function fn_wa_reply_apply(
    p_tenant_id uuid,
    p_provider_event_id text,
    p_from_phone text,
    p_body text,
    p_received_at timestamptz,
    p_stop boolean)
returns table (code text, opted_out boolean)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_phone text := fn_wa_phone(p_from_phone);
    v_received timestamptz := least(coalesce(p_received_at, now()), now());
    v_message_id uuid;
    v_lead_id uuid;
    v_student_id uuid;
begin
    if v_phone is null then
        return query select 'INVALID_PHONE'::text, false;
        return;
    end if;

    if p_provider_event_id is not null
       and exists (select 1 from whatsapp_replies r where r.tenant_id = p_tenant_id and r.provider_event_id = p_provider_event_id) then
        return query select 'DUPLICATE'::text, false;
        return;
    end if;

    select m.id, m.lead_id, m.student_id into v_message_id, v_lead_id, v_student_id
    from whatsapp_messages m
    where m.tenant_id = p_tenant_id and m.to_phone = v_phone and m.sent_at is not null
    order by m.sent_at desc
    limit 1;

    begin
        insert into whatsapp_replies (tenant_id, provider_event_id, from_phone, body, received_at, message_id, lead_id, student_id, opted_out)
        values (p_tenant_id, p_provider_event_id, v_phone, left(coalesce(p_body, ''), 1000), v_received,
                v_message_id, v_lead_id, v_student_id, coalesce(p_stop, false));
    exception when unique_violation then
        return query select 'DUPLICATE'::text, false;
        return;
    end;

    if v_message_id is not null then
        update whatsapp_messages m
        set replied_at = coalesce(m.replied_at, v_received)
        where m.id = v_message_id;
    end if;

    if coalesce(p_stop, false) then
        update leads l
        set whatsapp_opt_in = false
        where l.tenant_id = p_tenant_id and l.phone = v_phone and l.deleted_at is null and l.whatsapp_opt_in;

        -- A student who never opened the profile screen has no profile row yet; one is made with the choice already off.
        insert into student_profiles (user_id, tenant_id, whatsapp_reminders)
        select u.id, p_tenant_id, false
        from users u
        where u.tenant_id = p_tenant_id and u.role = 'Student' and u.deleted_at is null and fn_wa_phone(u.phone) = v_phone
        on conflict (user_id) do update set whatsapp_reminders = false
        where student_profiles.whatsapp_reminders;

        update whatsapp_messages m
        set status = 'skipped', error = 'The family asked to stop WhatsApp messages.', locked_at = null, locked_by = null
        where m.tenant_id = p_tenant_id and m.to_phone = v_phone and m.status = 'queued';
    end if;

    return query select 'ok'::text, coalesce(p_stop, false);
end;
$$;

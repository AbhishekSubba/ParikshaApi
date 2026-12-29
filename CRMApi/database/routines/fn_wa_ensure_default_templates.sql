-- Gives an institute that has no templates yet the six it will want on day one. They are marked approved: they only use
-- the plain words and variables WhatsApp accepts. Every routine that reads or writes templates calls this first, so the
-- first touch of the WhatsApp screen, or of a fee reminder, finds them there. An institute that already has any
-- template row (even a deleted one) is left alone, so a template the staff changed is never put back.
select app_drop_routine('fn_wa_ensure_default_templates');

create function fn_wa_ensure_default_templates(p_tenant_id uuid)
returns void
language plpgsql
as $$
declare
    v_today date := (now() at time zone 'Asia/Kolkata')::date;
begin
    if exists (select 1 from whatsapp_templates t where t.tenant_id = p_tenant_id) then
        return;
    end if;

    insert into whatsapp_templates
        (tenant_id, name, body, variables, status, purpose, suggested_audience, submitted_on, submitted_at, reviewed_at)
    values
        (p_tenant_id, 'Fee reminder',
         'Hello [Student name], your fee instalment of [Amount] is due on [Due date]. Please pay at the institute office or online. Ignore this message if you have already paid.',
         array['Student name', 'Amount', 'Due date'], 'approved', 'fee-reminder', 'overdue-fees', v_today, now(), now()),
        (p_tenant_id, 'Test reminder',
         'Hello [Student name], your test [Test name] is on [Test time]. Please sign in a few minutes early and keep your charger ready. All the best!',
         array['Student name', 'Test name', 'Test time'], 'approved', null, 'all-students', v_today, now(), now()),
        (p_tenant_id, 'Welcome',
         'Welcome, [Student name]! You are in the [Batch name] batch. Sign in with your Google account to see your tests and results.',
         array['Student name', 'Batch name'], 'approved', null, null, v_today, now(), now()),
        (p_tenant_id, 'Result announcement',
         'Hello [Student name], the results of [Test name] are out. Sign in to see your score, your rank and the analysis of every question.',
         array['Student name', 'Test name'], 'approved', null, 'all-students', v_today, now(), now()),
        (p_tenant_id, 'Demo class confirmation',
         'Hello [Student name], your demo class for [Batch name] is booked. We will call you before the class with the time and the place.',
         array['Student name', 'Batch name'], 'approved', null, null, v_today, now(), now()),
        (p_tenant_id, 'Fee quote',
         'Hello [Student name], here is your fee quote for [Batch name]: [Amount] for the whole course. Call us to book your seat.',
         array['Student name', 'Batch name', 'Amount'], 'approved', null, null, v_today, now(), now())
    on conflict do nothing;
end;
$$;

\set ON_ERROR_STOP on
\pset pager off
-- Module 7: WhatsApp messaging. Templates and their review, the groups a campaign can go to, campaigns and the send queue,
-- one-off messages to a lead or a student, WhatsApp's delivery reports, and what a family's STOP does.
-- Runs as the application role, after 01_content.sql (the two institutes) and 08_crm.sql (the series the batches link).
-- Dates are passed in, so "today" never moves under a test. Routines the worker runs as the platform are called with
-- app.platform switched on, and switched off again.

\echo '=== 9.1 helpers: phone numbers, rupees with Indian grouping, filling a template'
do $$
begin
  assert fn_wa_phone('9876543210') = '9876543210';
  assert fn_wa_phone('+91 98765-43210') = '9876543210', 'country code and punctuation';
  assert fn_wa_phone('098765 43210') = '9876543210', 'trunk zero';
  assert fn_wa_phone('919876543210') = '9876543210';
  assert fn_wa_phone('5876543210') is null, 'a mobile starts with 6, 7, 8 or 9';
  assert fn_wa_phone('98765') is null and fn_wa_phone('') is null and fn_wa_phone(null) is null and fn_wa_phone('abc') is null;
  assert fn_wa_phone('98765432101') is null, 'eleven digits that do not start with 0';

  assert fn_wa_inr(0) = '₹0', fn_wa_inr(0);
  assert fn_wa_inr(999) = '₹999';
  assert fn_wa_inr(1000) = '₹1,000';
  assert fn_wa_inr(12345) = '₹12,345';
  assert fn_wa_inr(123456) = '₹1,23,456';
  assert fn_wa_inr(120000) = '₹1,20,000';
  assert fn_wa_inr(1200000) = '₹12,00,000';
  assert fn_wa_inr(10000000) = '₹1,00,00,000';
  assert fn_wa_inr(1234.5) = '₹1,234.50', 'paise only when there are some: ' || fn_wa_inr(1234.5);
  assert fn_wa_inr(0.5) = '₹0.50';
  assert fn_wa_inr(99.999) = '₹100', 'rounded to paise first';
  assert fn_wa_inr(1500.00) = '₹1,500';
  assert fn_wa_inr(-1500) = '-₹1,500';
  assert fn_wa_inr(null) is null;

  assert fn_wa_fill('Hi [Student name], pay [Amount] by [Due date]. [Amount]!', '{"Student name":"Riya","Amount":"₹5,000"}')
         = 'Hi Riya, pay ₹5,000 by [Due date]. ₹5,000!', 'an unknown variable stays, a repeated one is filled twice';
  assert fn_wa_fill('Hi [Student name] [Amount]', '{"Student name":"[Amount]","Amount":"₹1"}') = 'Hi [Amount] ₹1', 'a value is never filled again';
  assert fn_wa_fill('a [b [Amount]', '{"Amount":"₹1"}') = 'a [b ₹1';
  assert fn_wa_fill('no brackets [] here', '{"x":"y"}') = 'no brackets [] here';
  assert fn_wa_fill(null, '{}') = '' and fn_wa_fill('x', null) = 'x';

  -- the day and time of a test, in Indian time (the pattern fn_wa_student_values uses)
  assert to_char(timestamptz '2026-12-06 03:30:00+00' at time zone 'Asia/Kolkata', 'Dy FMDD Mon, FMHH12:MI am') = 'Sun 6 Dec, 9:00 am',
         to_char(timestamptz '2026-12-06 03:30:00+00' at time zone 'Asia/Kolkata', 'Dy FMDD Mon, FMHH12:MI am');
  assert to_char(date '2026-11-02', 'FMDD Mon YYYY') = '2 Nov 2026';
end $$;

\echo '=== 9.2 fixtures: students, batches, fee plans, a test'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  sp uuid := '00000000-0000-7000-8000-000000000811';
  a uuid := '00000000-0000-7000-8000-000000000901'; b uuid := '00000000-0000-7000-8000-000000000902';
  c uuid := '00000000-0000-7000-8000-000000000903'; d uuid := '00000000-0000-7000-8000-000000000904';
  e uuid := '00000000-0000-7000-8000-000000000905'; f uuid := '00000000-0000-7000-8000-000000000906';
  g uuid := '00000000-0000-7000-8000-000000000907'; h uuid := '00000000-0000-7000-8000-000000000908';
  bx uuid := '00000000-0000-7000-8000-000000000911'; bz uuid := '00000000-0000-7000-8000-000000000913';
  bw uuid := '00000000-0000-7000-8000-000000000912';
  p uuid;
begin
  perform set_config('app.tenant_id', ta::text, true);
  perform fn_students_create(ta,a,'wa-a@kota.in','wa-a@kota.in','Anita Rao','9811100001','Kota');
  perform fn_students_create(ta,b,'wa-b@kota.in','wa-b@kota.in','Bharat Jain','+91 98111 00002','Kota');
  perform fn_students_create(ta,c,'wa-c@kota.in','wa-c@kota.in','Chitra Sen',null,'Kota');
  perform fn_students_create(ta,d,'wa-d@kota.in','wa-d@kota.in','Dev Nair','09811100004','Kota');
  perform fn_students_create(ta,e,'wa-e@kota.in','wa-e@kota.in','Esha Iyer','9811100005','Kota');
  perform fn_students_create(ta,f,'wa-f@kota.in','wa-f@kota.in','Farid Khan','9811100006','Kota');
  perform fn_students_create(ta,g,'wa-g@kota.in','wa-g@kota.in','Gita Pillai','9811100007','Kota');
  perform fn_students_create(ta,h,'wa-h@kota.in','wa-h@kota.in','Hari Om','9811100008','Kota');
  update users set status = 'disabled' where id = e;
  update student_profiles set whatsapp_reminders = false where user_id = b;

  assert fn_batches_create(ta,bx,u,'WA Batch X','jee','','',10,100000,date '2026-12-01',array[sp]) = 'ok';
  assert fn_batches_create(ta,bw,u,'WA Batch Y','jee','','',10,100000,date '2026-12-01',null) = 'ok';
  assert fn_batches_create(ta,bz,u,'WA Batch Z','jee','','',10,100000,date '2026-12-01',null) = 'ok';
  perform fn_batches_add_students(ta,u,bx,array[a,b,f]);
  perform fn_batches_add_students(ta,u,bz,array[g]);

  -- Anita: 50000 in two parts. The first is paid, 5000 of the second is paid, and it was due on 20 Nov: overdue, 25000 open.
  p := gen_random_uuid();
  insert into fee_plans (id, tenant_id, student_id, batch_id, course_fee, total_fee) values (p, ta, a, bx, 50000, 50000);
  insert into fee_instalments (tenant_id, plan_id, no, amount, due_on, paid_amount) values
    (ta, p, 1, 20000, date '2026-10-15', 20000), (ta, p, 2, 30000, date '2026-11-20', 5000);
  -- Bharat: overdue too, but he switched WhatsApp reminders off.
  p := gen_random_uuid();
  insert into fee_plans (id, tenant_id, student_id, batch_id, course_fee, total_fee) values (p, ta, b, bx, 10000, 10000);
  insert into fee_instalments (tenant_id, plan_id, no, amount, due_on, paid_amount) values (ta, p, 1, 10000, date '2026-11-01', 0);
  -- Chitra has a plan and no phone number. Dev owes nothing that is late. Hari has paid everything.
  p := gen_random_uuid();
  insert into fee_plans (id, tenant_id, student_id, course_fee, total_fee) values (p, ta, c, 10000, 10000);
  insert into fee_instalments (tenant_id, plan_id, no, amount, due_on, paid_amount) values (ta, p, 1, 10000, date '2026-11-01', 0);
  p := gen_random_uuid();
  insert into fee_plans (id, tenant_id, student_id, course_fee, total_fee) values (p, ta, d, 10000, 10000);
  insert into fee_instalments (tenant_id, plan_id, no, amount, due_on, paid_amount) values (ta, p, 1, 10000, date '2027-01-10', 0);
  p := gen_random_uuid();
  insert into fee_plans (id, tenant_id, student_id, course_fee, total_fee) values (p, ta, h, 10000, 10000);
  insert into fee_instalments (tenant_id, plan_id, no, amount, due_on, paid_amount) values (ta, p, 1, 10000, date '2026-11-01', 10000);

  -- The batch series is "JEE Batch Series", so Anita, Bharat and Farid hold it. A test of it opens in three days.
  insert into tests (tenant_id, series_id, exam_id, name, duration_minutes, status, opens_at, review_status)
  select ta, sp, x.id, 'WA Mock 1', 180, 'scheduled', now() + interval '3 days', 'approved' from exams x where x.code = 'jee-main';
  assert (select count(*) from series_subscriptions where series_id = sp and student_id in (a,b,f) and status = 'active') = 3;
end $$;

\echo '=== 9.3 templates: the defaults, create, update, review by WhatsApp'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  r record; t1 uuid; t2 uuid; tw uuid; n integer;
begin
  perform set_config('app.tenant_id', ta::text, true);
  assert (select count(*) from whatsapp_templates) = 0, 'nothing is made until the screen is opened';
  assert (select count(*) from fn_wa_templates_list(ta)) = 6, 'six templates to start with';
  assert (select count(*) from fn_wa_templates_list(ta)) = 6, 'and not six more the second time';
  assert (select count(*) from fn_wa_templates_list(ta) where status = 'approved') = 6;
  assert (select name from fn_wa_templates_list(ta) limit 1) = 'Demo class confirmation', 'approved, equally used: by name';
  select * into r from fn_wa_templates_get(ta,null,'fee-reminder');
  assert r.name = 'Fee reminder' and r.variables = array['Student name','Amount','Due date'] and r.suggested_audience = 'overdue-fees'
         and r.status = 'approved' and r.used_count = 0 and r.purpose = 'fee-reminder', r::text;
  assert (select count(*) from fn_wa_templates_get(ta,r.id,null)) = 1 and (select count(*) from fn_wa_templates_get(ta,gen_random_uuid(),null)) = 0;
  assert (select count(*) from fn_wa_templates_get(ta,null,null)) = 0, 'neither an id nor a purpose finds nothing';
  -- every default only uses variables the application knows, and is long enough for the table's check
  assert (select count(*) from whatsapp_templates
          where exists (select 1 from unnest(variables) v where v not in ('Student name','Amount','Batch name','Due date','Test name','Test time'))) = 0;

  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from whatsapp_templates) = 0, 'the other institute sees none of them';
  assert (select count(*) from fn_wa_templates_list(tb)) = 6, 'and has its own';
  assert (select count(*) from whatsapp_templates) = 6;
  perform set_config('app.tenant_id', ta::text, true);

  -- create
  select * into r from fn_wa_templates_create(ta,u,'  Holiday notice ','  Dear parent, the institute is closed before [Test name] on [Test time]. Classes resume the next day.  ',array['Test name','Test time']);
  assert r.code = 'ok', r::text;
  t1 := r.id;
  select * into r from fn_wa_templates_get(ta,t1,null);
  assert r.name = 'Holiday notice' and r.status = 'in-review' and r.used_count = 0 and r.purpose is null
         and r.submitted_on = (now() at time zone 'Asia/Kolkata')::date and r.rejection_reason is null
         and r.body = 'Dear parent, the institute is closed before [Test name] on [Test time]. Classes resume the next day.', 'trimmed: ' || r::text;
  assert (select code from fn_wa_templates_create(ta,u,'HOLIDAY NOTICE','Another body that is long enough to be saved.',array[]::text[])) = 'NAME_TAKEN', 'names are unique without case';
  assert (select code from fn_wa_templates_create(ta,u,'welcome','Another body that is long enough to be saved.',array[]::text[])) = 'NAME_TAKEN', 'also against a default';
  perform set_config('app.tenant_id', tb::text, true);
  assert (select code from fn_wa_templates_create(tb,null,'Holiday notice','Another body that is long enough to be saved.',array[]::text[])) = 'ok', 'another institute may reuse the name';
  perform set_config('app.tenant_id', ta::text, true);
  assert (select count(*) from fn_wa_templates_list(ta)) = 7;
  assert (select name from fn_wa_templates_list(ta) offset 6 limit 1) = 'Holiday notice', 'waiting ones come after the approved';

  -- a template that waits for WhatsApp cannot be changed
  assert (select code from fn_wa_templates_update(ta,t1,'Holiday notice','Dear parent, the institute is closed tomorrow. Classes resume the next day.',array[]::text[])) = 'IN_REVIEW';
  assert (select code from fn_wa_templates_update(ta,gen_random_uuid(),'Whatever','Dear parent, the institute is closed tomorrow.',array[]::text[])) = 'NOT_FOUND';

  -- the review job, as the platform
  perform set_config('app.platform', 'on', true);
  assert (select count(*) from fn_wa_templates_pending(10) where id = t1) = 1;
  assert (select provider_template_id from fn_wa_templates_pending(10) where id = t1) is null;
  assert (select count(*) from fn_wa_templates_pending(10)) = 2, 'the other institute''s waiting template too: ' || (select count(*) from fn_wa_templates_pending(10));
  assert not fn_wa_templates_set_provider(ta,t1,'Not the text that was sent','wa-1'), 'the text was changed meanwhile';
  assert fn_wa_templates_set_provider(ta,t1,(select body from whatsapp_templates where id = t1),'wa-1');
  assert not fn_wa_templates_set_provider(ta,t1,(select body from whatsapp_templates where id = t1),'wa-2'), 'it has its id already';
  assert not fn_wa_templates_review(ta,t1,'someone-else','approved',null), 'an answer about another submission';
  assert not fn_wa_templates_review(ta,t1,'wa-1','in-review',null), 'only approved or rejected';
  assert fn_wa_templates_review(ta,t1,'wa-1','approved',null);
  perform set_config('app.platform', 'off', true);
  select * into r from fn_wa_templates_get(ta,t1,null);
  assert r.status = 'approved' and r.rejection_reason is null, r::text;
  perform set_config('app.platform', 'on', true);
  assert not fn_wa_templates_review(ta,t1,'wa-1','rejected','too late'), 'it is no longer waiting';
  assert (select count(*) from fn_wa_templates_pending(10) where id = t1) = 0;
  perform set_config('app.platform', 'off', true);

  -- change an approved template: back to review, the old answer and reason gone
  assert (select code from fn_wa_templates_update(ta,t1,'welcome','Dear parent, the institute is closed tomorrow. Classes resume the next day.',array[]::text[])) = 'NAME_TAKEN', 'not another template''s name';
  select * into r from fn_wa_templates_update(ta,t1,'Holiday notice 2','Dear parent, the institute is closed tomorrow. Classes resume the next day.',array[]::text[]);
  assert r.code = 'ok' and r.id = t1, r::text;
  select * into r from fn_wa_templates_get(ta,t1,null);
  assert r.name = 'Holiday notice 2' and r.status = 'in-review' and cardinality(r.variables) = 0, r::text;
  assert (select provider_template_id from whatsapp_templates where id = t1) is null, 'it is sent to WhatsApp again';
  assert (select code from fn_wa_templates_update(ta,gen_random_uuid(),'x y z','body that is long enough for a template',array[]::text[])) = 'NOT_FOUND';
  perform set_config('app.tenant_id', tb::text, true);
  assert (select code from fn_wa_templates_update(tb,t1,'Stolen','body that is long enough for a template',array[]::text[])) = 'NOT_FOUND', 'not another institute''s template';
  perform set_config('app.tenant_id', ta::text, true);

  -- turned down, with a reason, then changed and sent again
  perform set_config('app.platform', 'on', true);
  assert fn_wa_templates_set_provider(ta,t1,(select body from whatsapp_templates where id = t1),'wa-3');
  assert fn_wa_templates_review(ta,t1,'wa-3','rejected','   Contains a link   ');
  perform set_config('app.platform', 'off', true);
  select * into r from fn_wa_templates_get(ta,t1,null);
  assert r.status = 'rejected' and r.rejection_reason = 'Contains a link', r::text;
  select * into r from fn_wa_templates_update(ta,t1,'Holiday notice 2','Dear parent, the institute is closed tomorrow, so there is no class.',array[]::text[]);
  assert r.code = 'ok', r::text;
  assert (select status from fn_wa_templates_get(ta,t1,null)) = 'in-review' and (select rejection_reason from fn_wa_templates_get(ta,t1,null)) is null;
  perform set_config('app.platform', 'on', true);
  assert fn_wa_templates_set_provider(ta,t1,(select body from whatsapp_templates where id = t1),'wa-4');
  assert fn_wa_templates_review(ta,t1,'wa-4','rejected',null);
  perform set_config('app.platform', 'off', true);
  assert (select rejection_reason from fn_wa_templates_get(ta,t1,null)) = 'WhatsApp did not say why.', 'a rejection always has a reason';
  assert (select used_count from fn_wa_templates_get(ta,t1,null)) = 0;
end $$;

\echo '=== 9.4 groups: who is in each, who agreed, and the details a template can use'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  a uuid := '00000000-0000-7000-8000-000000000901'; b uuid := '00000000-0000-7000-8000-000000000902';
  c uuid := '00000000-0000-7000-8000-000000000903'; d uuid := '00000000-0000-7000-8000-000000000904';
  e uuid := '00000000-0000-7000-8000-000000000905'; f uuid := '00000000-0000-7000-8000-000000000906';
  g uuid := '00000000-0000-7000-8000-000000000907'; h uuid := '00000000-0000-7000-8000-000000000908';
  bx uuid := '00000000-0000-7000-8000-000000000911'; bz uuid := '00000000-0000-7000-8000-000000000913';
  today date := date '2026-12-05'; mine uuid[]; r record; v jsonb;
begin
  mine := array[a,b,c,d,e,f,g,h];
  perform set_config('app.tenant_id', ta::text, true);

  -- all students: not Chitra (no phone) and not Esha (disabled)
  assert (select count(*) from fn_wa_audience_members(ta,'all-students',today) where student_id = any(mine)) = 6;
  assert (select count(*) from fn_wa_audience_members(ta,'all-students',today) where student_id in (c,e)) = 0;
  select * into r from fn_wa_audience_members(ta,'all-students',today) where student_id = b;
  assert r.phone = '9811100002' and not r.opted_in and r.batch_name = 'WA Batch X', 'phone is ten digits, and Bharat did not agree: ' || r::text;
  select * into r from fn_wa_audience_members(ta,'all-students',today) where student_id = d;
  assert r.phone = '9811100004' and r.opted_in and r.batch_id is null and r.batch_name is null, r::text;
  assert (select count(*) from fn_wa_audience_members(ta,'all-students',today) where student_id = any(array[a,f])) = 2;

  -- overdue fees: Anita and Bharat. Dev is not late, Hari paid, Chitra has no phone.
  assert (select string_agg(student_name, ',' order by student_name) from fn_wa_audience_members(ta,'overdue-fees',today) where student_id = any(mine)) = 'Anita Rao,Bharat Jain';
  assert (select count(*) from fn_wa_audience_members(ta,'overdue-fees',date '2026-10-01') where student_id = any(mine)) = 0, 'nothing was late in October';

  -- one batch
  assert (select string_agg(student_name, ',' order by student_name) from fn_wa_audience_members(ta,'batch:' || bx,today)) = 'Anita Rao,Bharat Jain,Farid Khan';
  assert (select count(*) from fn_wa_audience_members(ta,'batch:' || gen_random_uuid()::text,today)) = 0;
  assert (select count(*) from fn_wa_audience_members(ta,'batch:nonsense',today)) = 0 and (select count(*) from fn_wa_audience_members(ta,'group:all',today)) = 0
         and (select count(*) from fn_wa_audience_members(ta,null,today)) = 0, 'an unknown key holds nobody';

  -- the list for the dialog
  assert (select key from fn_wa_audiences(ta,today) limit 1) = 'overdue-fees';
  assert (select key from fn_wa_audiences(ta,today) offset 1 limit 1) = 'all-students';
  select * into r from fn_wa_audiences(ta,today) where key = 'batch:' || bx;
  assert r.name = 'WA Batch X' and r.recipients = 2 and r.skipped = 1, r::text;
  select * into r from fn_wa_audiences(ta,today) where key = 'batch:' || bz;
  assert r.recipients = 1 and r.skipped = 0, r::text;
  select * into r from fn_wa_audiences(ta,today) where key = 'overdue-fees';
  assert r.name is null and r.recipients >= 1 and r.skipped >= 1, r::text;
  select * into r from fn_wa_audiences(ta,today) where key = 'all-students';
  assert r.recipients = (select count(*) from fn_wa_audience_members(ta,'all-students',today) where opted_in)
         and r.skipped = (select count(*) from fn_wa_audience_members(ta,'all-students',today) where not opted_in), r::text;
  assert (select count(*) from fn_wa_audiences(ta,today) where key like 'batch:%') = (select count(*) from batches where deleted_at is null);
  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from fn_wa_audiences(tb,today) where recipients > 0 or skipped > 0) = 0, 'the other institute has none of our students';
  assert (select count(*) from fn_wa_audience_members(tb,'batch:' || bx,today)) = 0;
  perform set_config('app.tenant_id', ta::text, true);

  -- the details of one student
  v := fn_wa_student_values(ta,a);
  assert v ->> 'Student name' = 'Anita Rao' and v ->> 'Batch name' = 'WA Batch X', v::text;
  assert v ->> 'Amount' = '₹25,000' and v ->> 'Due date' = '20 Nov 2026', 'what the first open instalment still asks: ' || v::text;
  assert v ->> 'Test name' = 'WA Mock 1' and v ->> 'Test time' ~ '^[A-Z][a-z]{2} [0-9]{1,2} [A-Z][a-z]{2}, [0-9]{1,2}:[0-9]{2} (am|pm)$', v::text;
  v := fn_wa_student_values(ta,d);
  assert v ->> 'Amount' = '₹10,000' and v ->> 'Due date' = '10 Jan 2027' and not (v ? 'Batch name') and not (v ? 'Test name') and not (v ? 'Test time'), 'a missing detail is left out: ' || v::text;
  v := fn_wa_student_values(ta,h);
  assert not (v ? 'Amount') and not (v ? 'Due date') and v ->> 'Student name' = 'Hari Om', 'nothing is open for Hari: ' || v::text;
  v := fn_wa_student_values(ta,g);
  assert v ->> 'Batch name' = 'WA Batch Z' and not (v ? 'Test name'), 'Gita holds no series: ' || v::text;
  perform set_config('app.tenant_id', tb::text, true);
  assert not (fn_wa_student_values(tb,a) ? 'Student name'), 'another institute cannot read the student';
  perform set_config('app.tenant_id', ta::text, true);
end $$;

\echo '=== 9.5 campaigns: create, the refusals, list, one campaign'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  bx uuid := '00000000-0000-7000-8000-000000000911'; bw uuid := '00000000-0000-7000-8000-000000000912';
  bz uuid := '00000000-0000-7000-8000-000000000913';
  today date := date '2026-12-05';
  fee uuid; welcome uuid; holiday uuid; r record; later timestamptz := now() + interval '2 hours';
begin
  perform set_config('app.tenant_id', ta::text, true);
  select id into fee from fn_wa_templates_get(ta,null,'fee-reminder');
  select id into welcome from fn_wa_templates_list(ta) where name = 'Welcome';
  select id into holiday from fn_wa_templates_list(ta) where name = 'Holiday notice 2';

  assert (select code from fn_wa_campaigns_create(ta,u,'C-none',gen_random_uuid(),'all-students','now',null,today)) = 'TEMPLATE_NOT_FOUND';
  assert (select code from fn_wa_campaigns_create(ta,u,'C-none',holiday,'all-students','now',null,today)) = 'TEMPLATE_NOT_APPROVED', 'it was turned down';
  assert (select code from fn_wa_campaigns_create(ta,u,'C-none',fee,'group:all','now',null,today)) = 'AUDIENCE_NOT_FOUND';
  assert (select code from fn_wa_campaigns_create(ta,u,'C-none',fee,'batch:' || gen_random_uuid()::text,'now',null,today)) = 'AUDIENCE_NOT_FOUND', 'no such batch';
  assert (select code from fn_wa_campaigns_create(ta,u,'C-none',fee,'batch:nonsense','now',null,today)) = 'AUDIENCE_NOT_FOUND', 'not a batch key at all';
  assert (select code from fn_wa_campaigns_create(ta,u,'C-none',fee,null,'now',null,today)) = 'AUDIENCE_NOT_FOUND';
  assert (select code from fn_wa_campaigns_create(ta,u,'C-none',fee,'overdue-fees','now',null,date '2026-10-01')) = 'NOBODY_OPTED_IN', 'nobody was late in October';
  assert (select count(*) from whatsapp_campaigns) = 0, 'a refused campaign leaves nothing';

  -- a batch whose only student switched WhatsApp off
  perform fn_batches_add_students(ta,u,bw,array['00000000-0000-7000-8000-000000000902']::uuid[]);
  assert (select count(*) from fn_wa_audience_members(ta,'batch:' || bw,today) where opted_in) = 0;
  assert (select code from fn_wa_campaigns_create(ta,u,'C-none',welcome,'batch:' || bw,'now',null,today)) = 'NOBODY_OPTED_IN';
  perform fn_batches_add_students(ta,u,bx,array['00000000-0000-7000-8000-000000000902']::uuid[]);

  -- now, later, draft
  select * into r from fn_wa_campaigns_create(ta,u,'  Fee reminder to Batch X ',fee,'batch:' || bx,'now',null,today);
  assert r.code = 'ok' and r.recipients = 2, r::text;
  select * into r from fn_wa_campaigns_list(ta,r.id);
  assert r.name = 'Fee reminder to Batch X' and r.status = 'scheduled' and r.template_name = 'Fee reminder' and r.audience_key = 'batch:' || bx
         and r.audience_name = 'WA Batch X' and r.recipients = 2 and r.sent = 0 and r.delivered = 0 and r.read = 0 and r.replied = 0 and r.failed = 0 and r.skipped = 0
         and r.scheduled_at <= now(), r::text;
  select * into r from fn_wa_campaigns_create(ta,u,'Later one',welcome,'all-students','later',later,today);
  assert r.code = 'ok', r::text;
  assert (select status from fn_wa_campaigns_list(ta,r.id)) = 'scheduled' and (select scheduled_at from fn_wa_campaigns_list(ta,r.id)) = later;
  select * into r from fn_wa_campaigns_create(ta,u,'Draft one',welcome,'overdue-fees','draft',null,today);
  assert r.code = 'ok' and (select status from fn_wa_campaigns_list(ta,r.id)) = 'draft' and (select audience_name from fn_wa_campaigns_list(ta,r.id)) is null;
  assert (select count(*) from fn_wa_campaigns_list(ta,null)) = 3;
  assert (select name from fn_wa_campaigns_list(ta,null) limit 1) = 'Later one', 'latest time first';
  assert (select count(*) from fn_wa_campaigns_list(ta,gen_random_uuid())) = 0;

  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from fn_wa_campaigns_list(tb,null)) = 0, 'the other institute sees none';
  assert (select count(*) from fn_wa_campaigns_list(tb,(select id from whatsapp_campaigns limit 1))) = 0;
  perform set_config('app.tenant_id', ta::text, true);
end $$;

\echo '=== 9.6 starting a campaign: who gets it, what it says, and the queue'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  a uuid := '00000000-0000-7000-8000-000000000901'; f uuid := '00000000-0000-7000-8000-000000000906';
  today date := date '2026-12-05';
  c1 uuid; c2 uuid; c3 uuid; r record; m record; before_used integer;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select id into c1 from whatsapp_campaigns where name = 'Fee reminder to Batch X';
  select id into c2 from whatsapp_campaigns where name = 'Later one';
  select id into c3 from whatsapp_campaigns where name = 'Draft one';

  -- the worker finds the due one only
  perform set_config('app.platform', 'on', true);
  assert (select count(*) from fn_wa_campaigns_due(10) where id = c1) = 1 and (select count(*) from fn_wa_campaigns_due(10) where id in (c2,c3)) = 0;
  perform set_config('app.platform', 'off', true);
  assert (select code from fn_wa_campaigns_start(ta,c2,today)) = 'NOT_DUE', 'its time has not come';
  assert (select code from fn_wa_campaigns_start(ta,c3,today)) = 'NOT_DUE', 'a draft is not started';
  assert (select code from fn_wa_campaigns_start(ta,gen_random_uuid(),today)) = 'NOT_DUE';
  perform set_config('app.tenant_id', tb::text, true);
  assert (select code from fn_wa_campaigns_start(tb,c1,today)) = 'NOT_DUE', 'another institute cannot start it';
  perform set_config('app.tenant_id', ta::text, true);

  select * into r from fn_wa_campaigns_start(ta,c1,today);
  assert r.code = 'ok' and r.queued = 1 and r.skipped = 1, r::text;
  assert (select code from fn_wa_campaigns_start(ta,c1,today)) = 'NOT_DUE', 'a started campaign is not started twice';

  -- Anita gets the text with her details; Farid has no fee plan so the template cannot be filled for him; Bharat did not agree
  select * into m from whatsapp_messages where campaign_id = c1 and student_id = a;
  assert m.status = 'queued' and m.kind = 'campaign' and m.to_phone = '9811100001' and m.attempts = 0 and m.error is null and m.lead_id is null,  m::text;
  assert m.body = 'Hello Anita Rao, your fee instalment of ₹25,000 is due on 20 Nov 2026. Please pay at the institute office or online. Ignore this message if you have already paid.', m.body;
  assert m.variables ->> 'Amount' = '₹25,000';
  select * into m from whatsapp_messages where campaign_id = c1 and student_id = f;
  assert m.status = 'skipped' and m.error = 'Missing: Amount, Due date' and m.to_phone = '9811100006', m::text;
  assert (select count(*) from whatsapp_messages where campaign_id = c1) = 2, 'nothing for Bharat';
  select * into r from fn_wa_campaigns_list(ta,c1);
  assert r.status = 'sending' and r.recipients = 1 and r.sent = 0 and r.skipped = 1, r::text;
  assert (select used_count from fn_wa_templates_get(ta,null,'fee-reminder')) = 1, 'used once';

  -- a campaign nobody can be filled in for is finished at once
  select id into c2 from fn_wa_campaigns_create(ta,'00000000-0000-7000-8000-0000000000b1','Fee reminder to Batch Z',(select id from fn_wa_templates_get(ta,null,'fee-reminder')),
                                                'batch:00000000-0000-7000-8000-000000000913','now',null,today);
  select * into r from fn_wa_campaigns_start(ta,c2,today);
  assert r.code = 'ok' and r.queued = 0 and r.skipped = 1, r::text;
  select * into r from fn_wa_campaigns_list(ta,c2);
  assert r.status = 'sent' and r.recipients = 0 and r.skipped = 1, r::text;
  assert (select completed_at from whatsapp_campaigns where id = c2) is not null;

  -- the template changed after the campaign was made: wait while WhatsApp looks, drop it when WhatsApp says no
  select id into c2 from fn_wa_campaigns_create(ta,'00000000-0000-7000-8000-0000000000b1','Demo class',(select id from fn_wa_templates_list(ta) where name = 'Demo class confirmation'),
                                                'batch:00000000-0000-7000-8000-000000000911','now',null,today);
  perform fn_wa_templates_update(ta,(select id from fn_wa_templates_list(ta) where name = 'Demo class confirmation'),'Demo class confirmation',
                                 'Hello [Student name], your demo class for [Batch name] is booked for tomorrow morning.',array['Student name','Batch name']);
  assert (select code from fn_wa_campaigns_start(ta,c2,today)) = 'TEMPLATE_IN_REVIEW';
  assert (select status from whatsapp_campaigns where id = c2) = 'scheduled' and (select count(*) from whatsapp_messages where campaign_id = c2) = 0;
  perform set_config('app.platform', 'on', true);
  perform fn_wa_templates_set_provider(ta,(select id from fn_wa_templates_list(ta) where name = 'Demo class confirmation'),
                                       (select body from whatsapp_templates where name = 'Demo class confirmation' and tenant_id = ta),'wa-demo');
  perform fn_wa_templates_review(ta,(select id from fn_wa_templates_list(ta) where name = 'Demo class confirmation'),'wa-demo','rejected','Not allowed');
  perform set_config('app.platform', 'off', true);
  assert (select code from fn_wa_campaigns_start(ta,c2,today)) = 'TEMPLATE_UNAVAILABLE';
  assert (select count(*) from fn_wa_campaigns_list(ta,c2)) = 0, 'a dropped campaign is not listed';
end $$;

\echo '=== 9.7 the send queue: claim, retry, finish, stale locks'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  today date := date '2026-12-05';
  c1 uuid; c7 uuid; r record; m1 uuid; m2 uuid; n integer;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select id into c1 from whatsapp_campaigns where name = 'Fee reminder to Batch X';
  select id into m1 from whatsapp_messages where campaign_id = c1 and status = 'queued';

  perform set_config('app.platform', 'on', true);
  select * into r from fn_wa_messages_claim(10,'worker-1');
  assert r.id = m1 and r.tenant_id = ta and r.attempts = 1 and r.template_name = 'Fee reminder' and r.to_phone = '9811100001'
         and r.body like 'Hello Anita Rao%' and r.variables::jsonb ->> 'Amount' = '₹25,000', r::text;
  assert (select count(*) from fn_wa_messages_claim(10,'worker-2')) = 0, 'a message is taken once';
  perform set_config('app.platform', 'off', true);
  select * into r from whatsapp_messages where id = m1;
  assert r.status = 'sending' and r.locked_by = 'worker-1' and r.locked_at is not null, r::text;

  -- WhatsApp is busy: try again later. Not before then.
  assert fn_wa_messages_finish(m1,'retry',null,'WhatsApp answered 503',now() + interval '10 minutes');
  select * into r from whatsapp_messages where id = m1;
  assert r.status = 'queued' and r.error = 'WhatsApp answered 503' and r.locked_by is null and r.next_attempt_at > now() + interval '9 minutes' and r.attempts = 1, r::text;
  perform set_config('app.platform', 'on', true);
  assert (select count(*) from fn_wa_messages_claim(10,'worker-1')) = 0, 'not before the retry time';
  update whatsapp_messages set next_attempt_at = now() - interval '1 second' where id = m1;
  select * into r from fn_wa_messages_claim(10,'worker-1');
  assert r.id = m1 and r.attempts = 2, r::text;
  perform set_config('app.platform', 'off', true);

  assert fn_wa_messages_finish(m1,'sent','wamid.1',null,null);
  assert not fn_wa_messages_finish(m1,'sent','wamid.1',null,null), 'it is no longer being sent';
  select * into r from whatsapp_messages where id = m1;
  assert r.status = 'sent' and r.provider_message_id = 'wamid.1' and r.sent_at is not null and r.delivered_at is null and r.error is null, r::text;
  select * into r from fn_wa_campaigns_list(ta,c1);
  assert r.status = 'sent' and r.sent = 1 and r.delivered = 0 and r.skipped = 1 and r.failed = 0, 'nothing waits: ' || r::text;

  -- two messages, taken one at a time: the campaign is finished with the last
  select id into c7 from fn_wa_campaigns_create(ta,u,'Welcome batch X',(select id from fn_wa_templates_list(ta) where name = 'Welcome'),
                                                'batch:00000000-0000-7000-8000-000000000911','now',null,today);
  select * into r from fn_wa_campaigns_start(ta,c7,today);
  assert r.code = 'ok' and r.queued = 2 and r.skipped = 0, r::text;
  assert (select body from whatsapp_messages where campaign_id = c7 and to_phone = '9811100006') = 'Welcome, Farid Khan! You are in the WA Batch X batch. Sign in with your Google account to see your tests and results.';
  perform set_config('app.platform', 'on', true);
  select * into r from fn_wa_messages_claim(1,'worker-1');
  m1 := r.id;
  assert (select count(*) from fn_wa_messages_claim(1,'worker-1')) = 1, 'the second one';
  perform set_config('app.platform', 'off', true);
  select id into m2 from whatsapp_messages where campaign_id = c7 and id <> m1;
  assert fn_wa_messages_finish(m1,'delivered','wamid.2',null,null);
  select * into r from whatsapp_messages where id = m1;
  assert r.status = 'delivered' and r.sent_at is not null and r.delivered_at is not null, r::text;
  assert (select status from whatsapp_campaigns where id = c7) = 'sending', 'one more waits';
  assert fn_wa_messages_finish(m2,'failed',null,'Not a WhatsApp number',null);
  select * into r from fn_wa_campaigns_list(ta,c7);
  assert r.status = 'sent' and r.sent = 1 and r.delivered = 1 and r.failed = 1 and r.recipients = 2, r::text;
  assert (select error from whatsapp_messages where id = m2) = 'Not a WhatsApp number' and (select provider_message_id from whatsapp_messages where id = m2) is null;
  assert (select used_count from fn_wa_templates_list(ta) where name = 'Welcome') = 1;

  -- a worker that died: the message goes back, and after enough tries it is given up
  select id into c7 from fn_wa_campaigns_create(ta,u,'Welcome again',(select id from fn_wa_templates_list(ta) where name = 'Welcome'),
                                                'batch:00000000-0000-7000-8000-000000000913','now',null,today);
  assert (select queued from fn_wa_campaigns_start(ta,c7,today)) = 1;
  select id into m1 from whatsapp_messages where campaign_id = c7;
  perform set_config('app.platform', 'on', true);
  assert (select count(*) from fn_wa_messages_claim(10,'worker-dead')) = 1;
  assert fn_wa_messages_unlock_stale(10,5) = 0, 'it was only just taken';
  update whatsapp_messages set locked_at = now() - interval '30 minutes' where id = m1;
  assert fn_wa_messages_unlock_stale(10,5) = 1;
  select * into r from whatsapp_messages where id = m1;
  assert r.status = 'queued' and r.locked_by is null and r.attempts = 1, r::text;
  assert (select count(*) from fn_wa_messages_claim(10,'worker-1')) = 1;
  update whatsapp_messages set locked_at = now() - interval '30 minutes', attempts = 5 where id = m1;
  assert fn_wa_messages_unlock_stale(10,5) = 1;
  perform set_config('app.platform', 'off', true);
  select * into r from whatsapp_messages where id = m1;
  assert r.status = 'failed' and r.error like 'The worker stopped%', r::text;
  assert (select status from whatsapp_campaigns where id = c7) = 'sent', 'its last message failed, so the campaign is finished';
end $$;

\echo '=== 9.8 drafts, cancelling, and a campaign that is stopped half way'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  bx text := 'batch:00000000-0000-7000-8000-000000000911';
  today date := date '2026-12-05';
  welcome uuid; c3 uuid; c4 uuid; c5 uuid; r record; n integer;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select id into welcome from fn_wa_templates_list(ta) where name = 'Welcome';
  select id into c3 from whatsapp_campaigns where name = 'Draft one';

  assert (select code from fn_wa_campaigns_launch(ta,gen_random_uuid())) = 'NOT_FOUND';
  perform set_config('app.tenant_id', tb::text, true);
  assert (select code from fn_wa_campaigns_launch(tb,c3)) = 'NOT_FOUND', 'not another institute''s draft';
  perform set_config('app.tenant_id', ta::text, true);
  assert (select code from fn_wa_campaigns_launch(ta,c3)) = 'ok';
  assert (select status from whatsapp_campaigns where id = c3) = 'scheduled' and (select scheduled_at from whatsapp_campaigns where id = c3) <= now();
  assert (select code from fn_wa_campaigns_launch(ta,c3)) = 'NOT_DRAFT', 'only a draft can be launched';

  -- a draft whose template was changed since cannot be launched
  select id into c4 from fn_wa_campaigns_create(ta,u,'Draft with a template that changes',welcome,bx,'draft',null,today);
  perform fn_wa_templates_update(ta,welcome,'Welcome','Welcome, [Student name]! You are in the [Batch name] batch. Sign in to see your tests.',array['Student name','Batch name']);
  assert (select code from fn_wa_campaigns_launch(ta,c4)) = 'TEMPLATE_NOT_APPROVED';
  perform set_config('app.platform', 'on', true);
  perform fn_wa_templates_set_provider(ta,welcome,(select body from whatsapp_templates where id = welcome),'wa-welcome');
  perform fn_wa_templates_review(ta,welcome,'wa-welcome','approved',null);
  perform set_config('app.platform', 'off', true);
  assert (select code from fn_wa_campaigns_launch(ta,c4)) = 'ok';

  -- cancel: a scheduled campaign is dropped; one that is sending keeps what was sent and drops the rest
  select id into c5 from fn_wa_campaigns_create(ta,u,'To cancel',welcome,bx,'later',now() + interval '1 day',today);
  select * into r from fn_wa_campaigns_cancel(ta,c5);
  assert r.code = 'ok' and r.stopped = 0, r::text;
  assert (select count(*) from fn_wa_campaigns_list(ta,c5)) = 0 and (select code from fn_wa_campaigns_cancel(ta,c5)) = 'NOT_FOUND';
  perform set_config('app.platform', 'on', true);
  assert (select count(*) from fn_wa_campaigns_due(10) where id = c5) = 0, 'a cancelled campaign is never due';
  perform set_config('app.platform', 'off', true);
  assert (select code from fn_wa_campaigns_start(ta,c5,today)) = 'NOT_DUE';

  assert (select queued from fn_wa_campaigns_start(ta,c4,today)) = 2;
  perform set_config('app.platform', 'on', true);
  assert (select count(*) from fn_wa_messages_claim(1,'worker-1')) = 1;
  perform set_config('app.platform', 'off', true);
  perform fn_wa_messages_finish((select id from whatsapp_messages where campaign_id = c4 and status = 'sending'),'sent','wamid.c4',null,null);
  select * into r from fn_wa_campaigns_cancel(ta,c4);
  assert r.code = 'ok' and r.stopped = 1, 'the one still waiting was dropped: ' || r::text;
  assert (select count(*) from whatsapp_messages where campaign_id = c4 and status = 'sent') = 1;
  assert (select count(*) from whatsapp_messages where campaign_id = c4 and status = 'skipped' and error = 'The campaign was cancelled.') = 1;

  -- a finished campaign cannot be cancelled
  assert (select code from fn_wa_campaigns_cancel(ta,(select id from whatsapp_campaigns where name = 'Fee reminder to Batch X'))) = 'ALREADY_SENT';
end $$;

\echo '=== 9.9 one message to a lead, one fee reminder to a student'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  e1 uuid := '00000000-0000-7000-8000-0000000008b1';
  c uuid := '00000000-0000-7000-8000-000000000903'; d uuid := '00000000-0000-7000-8000-000000000904';
  a uuid := '00000000-0000-7000-8000-000000000901'; b uuid := '00000000-0000-7000-8000-000000000902';
  h uuid := '00000000-0000-7000-8000-000000000908'; g uuid := '00000000-0000-7000-8000-000000000907';
  l1 uuid := '00000000-0000-7000-8000-000000000941'; l2 uuid := '00000000-0000-7000-8000-000000000942';
  quote uuid; welcome uuid; fee uuid; testrem uuid; r record; ev integer; used integer;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select id into e1 from users where tenant_id = ta and email = 'asha@kota.in';
  select * into r from fn_leads_create(ta,l1,e1,'Asha Counsellor','Kavya Menon','9822200001',null,null,'Pune',null,'jee-main',2028,'class-11','instagram',null,'Morning Batch',e1,120000,40000,3,true,null);
  assert r.code = 'ok', r::text;
  select * into r from fn_leads_create(ta,l2,e1,'Asha Counsellor','Lakshman Rao','9822200002',null,null,'Pune',null,'jee-main',2028,'class-11','instagram',null,null,e1,120000,40000,3,false,null);
  assert r.code = 'ok', r::text;
  update leads set scholarship_percent = 25 where id = l1;
  select id into quote from fn_wa_templates_list(ta) where name = 'Fee quote';
  select id into welcome from fn_wa_templates_list(ta) where name = 'Welcome';
  select id into testrem from fn_wa_templates_list(ta) where name = 'Test reminder';
  select id into fee from fn_wa_templates_get(ta,null,'fee-reminder');

  -- to a lead
  select * into r from fn_wa_prepare_lead(ta,l1,quote);
  assert r.code = 'ok' and r.to_phone = '9822200001' and r.template_name = 'Fee quote' and r.recipient_name = 'Kavya Menon' and cardinality(r.missing) = 0, r::text;
  assert r.body = 'Hello Kavya Menon, here is your fee quote for Morning Batch: ₹90,000 for the whole course. Call us to book your seat.', 'payable after the scholarship: ' || r.body;
  assert (select code from fn_wa_prepare_lead(ta,l2,quote)) = 'NO_CONSENT';
  assert (select code from fn_wa_prepare_lead(ta,gen_random_uuid(),quote)) = 'LEAD_NOT_FOUND';
  assert (select code from fn_wa_prepare_lead(ta,l1,gen_random_uuid())) = 'TEMPLATE_NOT_FOUND';
  assert (select code from fn_wa_prepare_lead(ta,l1,(select id from whatsapp_templates where name = 'Holiday notice 2' and tenant_id = ta))) = 'TEMPLATE_NOT_APPROVED';
  select * into r from fn_wa_prepare_lead(ta,l1,testrem);
  assert r.code = 'DETAILS_MISSING' and r.missing = array['Test name','Test time'], 'a lead has no test: ' || r::text;
  perform set_config('app.tenant_id', tb::text, true);
  assert (select code from fn_wa_prepare_lead(tb,l1,quote)) = 'LEAD_NOT_FOUND', 'not another institute''s lead';
  perform set_config('app.tenant_id', ta::text, true);
  assert (select count(*) from whatsapp_messages where lead_id = l1) = 0, 'preparing writes nothing';

  select count(*) into ev from lead_events where lead_id = l1;
  select used_count into used from fn_wa_templates_list(ta) where id = quote;
  select * into r from fn_wa_messages_record(ta,e1,'Asha Counsellor','lead',quote,'Fee quote',l1,null,'9822200001',
                                              'Hello Kavya Menon, here is your fee quote.','{"Student name":"Kavya Menon"}'::jsonb,'wamid.lead1',false);
  assert r.message_id is not null and r.event_id is not null and r.lead_id = l1 and r.code = 'whatsapp-sent' and r.params::jsonb ->> 'template' = 'Fee quote'
         and r.body = 'Hello Kavya Menon, here is your fee quote.' and r.by_name = 'Asha Counsellor' and r.at is not null, r::text;
  assert (select count(*) from lead_events where lead_id = l1) = ev + 1, 'one line on the timeline';
  assert (select used_count from fn_wa_templates_list(ta) where id = quote) = used + 1;
  select * into r from whatsapp_messages where lead_id = l1;
  assert r.kind = 'lead' and r.status = 'sent' and r.attempts = 1 and r.provider_message_id = 'wamid.lead1' and r.sent_at is not null and r.delivered_at is null
         and r.to_phone = '9822200001' and r.student_id is null and r.created_by = e1, r::text;
  select * into r from fn_wa_messages_record(ta,e1,'Asha Counsellor','lead',quote,'Fee quote',l1,null,'9822200001','Second message to the lead.',null,'wamid.lead2',true);
  assert (select status from whatsapp_messages where provider_message_id = 'wamid.lead2') = 'delivered' and (select delivered_at from whatsapp_messages where provider_message_id = 'wamid.lead2') is not null;

  -- a fee reminder to a student
  select * into r from fn_wa_prepare_fee_reminder(ta,a);
  assert r.code = 'ok' and r.recipient_name = 'Anita Rao' and r.to_phone = '9811100001' and r.template_name = 'Fee reminder' and cardinality(r.missing) = 0
         and r.body like 'Hello Anita Rao, your fee instalment of ₹25,000 is due on 20 Nov 2026.%', r::text;
  assert (select code from fn_wa_prepare_fee_reminder(ta,b)) = 'NO_CONSENT';
  assert (select code from fn_wa_prepare_fee_reminder(ta,h)) = 'NOTHING_DUE', 'everything is paid';
  assert (select code from fn_wa_prepare_fee_reminder(ta,g)) = 'STUDENT_NOT_FOUND', 'no fee plan';
  assert (select code from fn_wa_prepare_fee_reminder(ta,gen_random_uuid())) = 'STUDENT_NOT_FOUND';
  assert (select code from fn_wa_prepare_fee_reminder(ta,c)) = 'NO_PHONE';
  assert (select recipient_name from fn_wa_prepare_fee_reminder(ta,b)) = 'Bharat Jain', 'the name is there for the message to staff';
  perform set_config('app.tenant_id', tb::text, true);
  assert (select code from fn_wa_prepare_fee_reminder(tb,a)) = 'STUDENT_NOT_FOUND';
  perform set_config('app.tenant_id', ta::text, true);

  select * into r from fn_wa_messages_record(ta,e1,'Asha Counsellor','fee-reminder',fee,'Fee reminder',null,a,'9811100001','Hello Anita Rao, ...','{}','wamid.fee1',false);
  assert r.message_id is not null and r.event_id is null and r.code is null, r::text;
  select * into r from whatsapp_messages where provider_message_id = 'wamid.fee1';
  assert r.kind = 'fee-reminder' and r.student_id = a and r.lead_id is null and r.campaign_id is null, r::text;

  -- the template was edited: a fee reminder waits until WhatsApp approves it
  perform fn_wa_templates_update(ta,fee,'Fee reminder','Hello [Student name], your fee of [Amount] is due on [Due date]. Please pay soon.',array['Student name','Amount','Due date']);
  assert (select code from fn_wa_prepare_fee_reminder(ta,a)) = 'TEMPLATE_NOT_APPROVED';
  perform set_config('app.platform', 'on', true);
  perform fn_wa_templates_set_provider(ta,fee,(select body from whatsapp_templates where id = fee),'wa-fee');
  perform fn_wa_templates_review(ta,fee,'wa-fee','approved',null);
  perform set_config('app.platform', 'off', true);
  assert (select code from fn_wa_prepare_fee_reminder(ta,a)) = 'ok';

  -- the template now needs a detail the reminder cannot have
  perform fn_wa_templates_update(ta,fee,'Fee reminder','Hello [Student name], your fee of [Amount] is due on [Due date]. Your next test is [Test name].',array['Student name','Amount','Due date','Test name']);
  perform set_config('app.platform', 'on', true);
  perform fn_wa_templates_set_provider(ta,fee,(select body from whatsapp_templates where id = fee),'wa-fee2');
  perform fn_wa_templates_review(ta,fee,'wa-fee2','approved',null);
  perform set_config('app.platform', 'off', true);
  assert (select code from fn_wa_prepare_fee_reminder(ta,a)) = 'ok', 'Anita has a test coming';
  select * into r from fn_wa_prepare_fee_reminder(ta,d);
  assert r.code = 'DETAILS_MISSING' and r.missing = array['Test name'], r::text;
end $$;

\echo '=== 9.10 what WhatsApp reports back: delivered, read, failed, in any order'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  r record; t0 timestamptz := now() - interval '1 hour';
begin
  perform set_config('app.tenant_id', ta::text, true);
  assert fn_wa_status_apply(ta,'wamid.fee1','delivered',t0,null) = 'ok';
  select * into r from whatsapp_messages where provider_message_id = 'wamid.fee1';
  assert r.status = 'delivered' and r.delivered_at = t0, r::text;
  assert fn_wa_status_apply(ta,'wamid.fee1','delivered',now(),null) = 'ok';
  assert (select delivered_at from whatsapp_messages where provider_message_id = 'wamid.fee1') = t0, 'the first report stays';
  assert fn_wa_status_apply(ta,'wamid.fee1','read',t0 + interval '5 minutes',null) = 'ok';
  select * into r from whatsapp_messages where provider_message_id = 'wamid.fee1';
  assert r.status = 'read' and r.read_at = t0 + interval '5 minutes', r::text;
  assert fn_wa_status_apply(ta,'wamid.fee1','delivered',now(),null) = 'ok' and (select status from whatsapp_messages where provider_message_id = 'wamid.fee1') = 'read', 'never back to delivered';
  assert fn_wa_status_apply(ta,'wamid.fee1','failed',now(),'late') = 'IGNORED' and (select status from whatsapp_messages where provider_message_id = 'wamid.fee1') = 'read';
  assert fn_wa_status_apply(ta,'wamid.fee1','sent',now(),null) = 'IGNORED';
  assert fn_wa_status_apply(ta,'wamid.nobody','read',now(),null) = 'UNKNOWN_MESSAGE';

  -- read before delivered is reported (they arrive out of order): both times are set
  assert fn_wa_status_apply(ta,'wamid.lead1','read',t0,null) = 'ok';
  select * into r from whatsapp_messages where provider_message_id = 'wamid.lead1';
  assert r.status = 'read' and r.delivered_at = t0 and r.read_at = t0, r::text;

  -- failed after "sent"
  assert (select status from whatsapp_messages where provider_message_id = 'wamid.c4') = 'sent';
  assert fn_wa_status_apply(ta,'wamid.c4','failed',now(),null) = 'ok';
  select * into r from whatsapp_messages where provider_message_id = 'wamid.c4';
  assert r.status = 'failed' and r.error = 'WhatsApp could not deliver the message.', r::text;

  -- a report in the future is not believed
  assert fn_wa_status_apply(ta,'wamid.2','delivered',now() + interval '5 days',null) = 'ok';
  assert (select delivered_at from whatsapp_messages where provider_message_id = 'wamid.2') <= now();

  perform set_config('app.tenant_id', tb::text, true);
  assert fn_wa_status_apply(tb,'wamid.fee1','read',now(),null) = 'UNKNOWN_MESSAGE', 'another institute cannot report on it';
  perform set_config('app.tenant_id', ta::text, true);
  assert (select count(*) from fn_wa_campaigns_list(ta,null) where read > 0 or delivered > 0) >= 1;
end $$;

\echo '=== 9.11 what a family writes back, and STOP'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  a uuid := '00000000-0000-7000-8000-000000000901';
  l1 uuid := '00000000-0000-7000-8000-000000000941';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  r record; m uuid; c uuid; q uuid; t0 timestamptz := now() - interval '10 minutes';
begin
  perform set_config('app.tenant_id', ta::text, true);
  -- an ordinary reply, written with a country code, belongs to the last message sent to that number
  select * into r from fn_wa_reply_apply(ta,'evt-1','+91 98111 00001','Thank you, I will pay today',t0,false);
  assert r.code = 'ok' and not r.opted_out, r::text;
  select * into r from whatsapp_replies where provider_event_id = 'evt-1';
  assert r.from_phone = '9811100001' and r.body = 'Thank you, I will pay today' and r.student_id = a and r.message_id is not null and not r.opted_out and r.received_at = t0, r::text;
  assert (select replied_at from whatsapp_messages where id = (select message_id from whatsapp_replies where provider_event_id = 'evt-1')) = t0;
  assert (select code from fn_wa_reply_apply(ta,'evt-1','9811100001','again',now(),false)) = 'DUPLICATE';
  assert (select count(*) from whatsapp_replies where from_phone = '9811100001') = 1;
  assert (select code from fn_wa_reply_apply(ta,'evt-2','12345','hello',now(),false)) = 'INVALID_PHONE';
  assert (select count(*) from fn_wa_campaigns_list(ta,null) where replied > 0) = 0, 'a reply to a one-off message is not counted on a campaign';
  -- a number we never wrote to: the reply is kept, it belongs to nothing
  assert (select code from fn_wa_reply_apply(ta,'evt-3','9000000555','who is this',now(),false)) = 'ok';
  select * into r from whatsapp_replies where provider_event_id = 'evt-3';
  assert r.message_id is null and r.student_id is null and r.lead_id is null, r::text;
  assert (select code from fn_wa_reply_apply(ta,null,'9000000555','no event id',now(),false)) = 'ok' and (select code from fn_wa_reply_apply(ta,null,'9000000555','no event id',now(),false)) = 'ok', 'without an id every report is stored';
  assert length((select body from whatsapp_replies where provider_event_id = 'evt-3')) = 11;
  select * into r from fn_wa_reply_apply(ta,'evt-4','9000000555',repeat('x',2000),now() + interval '1 day',false);
  assert (select length(body) from whatsapp_replies where provider_event_id = 'evt-4') = 1000 and (select received_at from whatsapp_replies where provider_event_id = 'evt-4') <= now(), 'cut to 1000 and not from the future';

  -- STOP: the student and the lead who share this number are switched off, and what waits for them is dropped
  update leads set phone = '9811100001' where id = l1;
  select id into c from fn_wa_campaigns_create(ta,u,'Test reminder to all of X',(select id from fn_wa_templates_list(ta) where name = 'Test reminder'),
                                               'batch:00000000-0000-7000-8000-000000000911','now',null,date '2026-12-05');
  select * into r from fn_wa_campaigns_start(ta,c,date '2026-12-05');
  assert r.code = 'ok' and r.queued = 2 and r.skipped = 0, 'Anita and Farid agreed and both hold the series with the test: ' || r::text;
  assert (select count(*) from whatsapp_messages where campaign_id = c and status = 'queued' and to_phone = '9811100001') = 1;
  assert (select whatsapp_opt_in from leads where id = l1) and (select whatsapp_reminders from student_profiles where user_id = a);
  select * into r from fn_wa_reply_apply(ta,'evt-5','9811100001','STOP',now(),true);
  assert r.code = 'ok' and r.opted_out, r::text;
  assert not (select whatsapp_opt_in from leads where id = l1), 'the lead is off';
  assert not (select whatsapp_reminders from student_profiles where user_id = a), 'the student is off';
  assert (select opted_out from whatsapp_replies where provider_event_id = 'evt-5');
  select * into r from whatsapp_messages where campaign_id = c and to_phone = '9811100001';
  assert r.status = 'skipped' and r.error = 'The family asked to stop WhatsApp messages.', r::text;
  assert (select count(*) from fn_wa_audience_members(ta,'batch:00000000-0000-7000-8000-000000000911','2026-12-05') where student_id = a and opted_in) = 0, 'Anita is no longer in any campaign';
  assert (select code from fn_wa_prepare_lead(ta,l1,(select id from fn_wa_templates_list(ta) where name = 'Fee quote'))) = 'NO_CONSENT';
  assert (select code from fn_wa_prepare_fee_reminder(ta,a)) = 'NO_CONSENT';
  assert (select code from fn_wa_reply_apply(ta,'evt-5','9811100001','STOP',now(),true)) = 'DUPLICATE', 'the same STOP twice is stored once';

  -- STOP from a student who never opened the profile screen, so has no profile row yet: one is made with the choice off
  insert into users (id, tenant_id, email, email_key, full_name, phone, role, status)
  values ('00000000-0000-7000-8000-000000000909', ta, 'wa-i@kota.in', 'wa-i@kota.in', 'Ila Menon', '9811100009', 'Student', 'invited');
  assert (select count(*) from student_profiles where user_id = '00000000-0000-7000-8000-000000000909') = 0;
  select * into r from fn_wa_reply_apply(ta,'evt-6','9811100009','unsubscribe',now(),true);
  assert r.code = 'ok' and r.opted_out, r::text;
  assert not (select whatsapp_reminders from student_profiles where user_id = '00000000-0000-7000-8000-000000000909');

  -- the other institute is unaffected by our STOP, and cannot see our replies
  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from whatsapp_replies) = 0 and (select count(*) from whatsapp_messages) = 0 and (select count(*) from whatsapp_campaigns) = 0;
  assert (select count(*) from whatsapp_templates where tenant_id = ta) = 0, 'and none of our templates';
end $$;

\echo '=== 9.12 the application role: no deletes, no tampering across institutes'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  failed boolean;
begin
  perform set_config('app.tenant_id', ta::text, true);
  failed := false;
  begin delete from whatsapp_messages; exception when insufficient_privilege then failed := true; end;
  assert failed, 'messages are never deleted';
  failed := false;
  begin delete from whatsapp_templates; exception when insufficient_privilege then failed := true; end;
  assert failed, 'templates are never deleted';
  failed := false;
  begin update whatsapp_replies set body = 'changed'; exception when insufficient_privilege then failed := true; end;
  assert failed, 'a reply is written once';

  -- a row for the other institute cannot be written
  failed := false;
  begin
    insert into whatsapp_templates (tenant_id, name, body, status) values (tb, 'Sneaky', 'A template for another institute that is long enough.', 'approved');
  exception when insufficient_privilege then failed := true; end;
  assert failed, 'row-level security stops it';
  assert (select count(*) from whatsapp_messages where tenant_id = tb) = 0 and (select count(*) from whatsapp_campaigns where tenant_id = tb) = 0;

  -- the checks of the tables themselves
  failed := false;
  begin
    insert into whatsapp_messages (tenant_id, kind, template_id, to_phone, body, status)
    values (ta, 'lead', (select id from whatsapp_templates where tenant_id = ta limit 1), '12345', 'hi', 'queued');
  exception when check_violation then failed := true; end;
  assert failed, 'a queued message needs a real phone number';
  failed := false;
  begin
    insert into whatsapp_messages (tenant_id, kind, template_id, to_phone, body, status)
    values (ta, 'campaign', (select id from whatsapp_templates where tenant_id = ta limit 1), '9811100001', 'hi', 'queued');
  exception when check_violation then failed := true; end;
  assert failed, 'a campaign message belongs to a campaign';
  failed := false;
  begin
    insert into whatsapp_templates (tenant_id, name, body, status) values (ta, 'No reason', 'A rejected template without a reason is not allowed.', 'rejected');
  exception when check_violation then failed := true; end;
  assert failed, 'a rejected template says why';
end $$;

\echo 'MESSAGING OK'

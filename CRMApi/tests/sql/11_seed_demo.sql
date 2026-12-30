\set ON_ERROR_STOP on
\pset pager off
-- Module 8: the demo data. fn_seed_demo_data fills an institute once with students, batches, fees, receipts, leads, series, a test and
-- the WhatsApp templates, using the routines the application uses. Runs as the application role, after 01_content.sql.

\echo '=== 11.1 a new institute, its people and a few sample questions'
do $$
declare
  tc uuid := '00000000-0000-7000-8000-00000000d3a3';
  adm uuid := '00000000-0000-7000-8000-00000000d3b3'; cns uuid := '00000000-0000-7000-8000-00000000d3c3';
  s1 uuid := '00000000-0000-7000-8000-000000001101'; s2 uuid := '00000000-0000-7000-8000-000000001102';
  jsid uuid; jtid uuid; i integer;
  opts jsonb := '[{"key":"A","html":"<p>one</p>","correct":false,"ord":1},{"key":"B","html":"<p>two</p>","correct":true,"ord":2},{"key":"C","html":"<p>three</p>","correct":false,"ord":3},{"key":"D","html":"<p>four</p>","correct":false,"ord":4}]';
begin
  perform set_config('app.platform', 'on', true);
  perform 1 from fn_tenants_create(tc,'demo-test','Demo Test','Demo Test Pvt','active','growth','i@d.in',null,'1 Rd',null,'Pune','27','411001',false,null,null,adm,'demo.admin@example.com','demo.admin@example.com','Demo Admin');
  perform set_config('app.platform', 'off', true);
  perform set_config('app.tenant_id', tc::text, true);
  perform fn_staff_create(tc,cns,'demo.counsellor@example.com','demo.counsellor@example.com','Kavita Joshi','Counsellor','Pune');
  perform fn_students_create(tc,s1,'demo.student1@example.com','demo.student1@example.com','Aarav Sharma',null,'Pune');
  perform fn_students_create(tc,s2,'demo.student2@example.com','demo.student2@example.com','Diya Mehta',null,'Kota');
  select subject_id, topic_id into jsid, jtid from fn_taxonomy_resolve(tc,'jee','Physics','Gravitation');
  for i in 1..4 loop
    perform fn_question_create(tc,gen_random_uuid(),adm,'jee',jsid,jtid,'single','easy','<p>Seed question '||i||'?</p>','Seed question '||i||'?',md5('seed-'||i),'<p>B.</p>',4,1,null,null,null,null,null,'published',opts,null,null,null,null,null);
  end loop;
  assert (select count(*) from batches) = 0 and (select count(*) from leads) = 0;
end $$;

\echo '=== 11.2 the first call fills the institute'
do $$
declare
  tc uuid := '00000000-0000-7000-8000-00000000d3a3'; adm uuid := '00000000-0000-7000-8000-00000000d3b3';
  r record; today date := (now() at time zone 'Asia/Kolkata')::date;
begin
  perform set_config('app.tenant_id', tc::text, true);
  select * into r from fn_seed_demo_data(tc, adm, today);
  assert r.code = 'ok', r::text;
  assert r.students = 10 and r.batches = 3 and r.leads = 9 and r.payments = 12 and r.tests = 1, r::text;

  assert (select count(*) from users where role = 'Student') = 12, 'the two that were there and ten new ones';
  assert (select count(*) from batches where deleted_at is null) = 3;
  assert (select count(*) from batch_students where left_on is null) = 12, 'everyone but the two... is in a batch: 7 + 3 + 2';
  assert (select count(*) from batch_students bs join batches b on b.id = bs.batch_id where b.name = 'JEE Main 2028 - Morning' and bs.left_on is null) = 7;
  assert (select count(*) from batch_students bs join batches b on b.id = bs.batch_id where b.name = 'NEET 2027 - Evening' and bs.left_on is null) = 3;
  assert (select count(*) from batch_students bs join batches b on b.id = bs.batch_id where b.name = 'SSC CGL Foundation' and bs.left_on is null) = 2;

  assert (select count(*) from test_series where status = 'published' and deleted_at is null) = 2, 'both series are published';
  assert (select count(*) from series_coupons where code = 'WELCOME10') = 1;
  assert (select count(*) from series_subscriptions where status = 'active') >= 10, 'a batch series is given to the students of the batch';

  assert (select count(*) from tests where deleted_at is null) = 1;
  assert (select count(*) from test_questions) = 4, 'the four sample questions';
  assert (select status from tests) = 'scheduled' and (select opens_at from tests) = ((today + 2)::timestamp + interval '9 hours') at time zone 'Asia/Kolkata';

  -- every lead stage is on the board, and the follow-ups are dated from today
  assert (select count(distinct stage) from leads) = 5, 'new, contacted, demo-booked, negotiation, lost';
  assert (select count(*) from leads where stage = 'lost' and lost_reason is not null) = 2;
  assert (select count(*) from follow_ups where not done) >= 5, 'the follow-ups are booked';
  assert (select count(*) from leads where counsellor_id = '00000000-0000-7000-8000-00000000d3c3') = 9, 'the counsellor owns them';

  -- money: 12 payments with a receipt each, and the instalments add up
  assert (select count(*) from payments where status = 'paid') = 12;
  assert (select count(*) from receipts where doc_type = 'receipt') = 12, 'a receipt each (the institute is not GST registered)';
  assert (select coalesce(sum(paid_amount), 0) from fee_instalments) = (select sum(amount) from payments where status = 'paid'), 'paid adds up to what came in';
  assert (select sum(amount) from payments where status = 'paid') = 40000*3 + 40000*2 + 40000 + 55000 + 75000 + 150000 + 10000;
  assert (select count(*) from fee_plans) = 12;

  -- the fee screen has every state
  assert (select count(distinct status) from fn_fees_list(tc, null, null, null, null, today, 0, null)) >= 3, 'paid, due and overdue are all there';
  assert (select count(*) from fn_fees_list(tc, null, null, 'overdue', null, today, 0, null)) >= 3;

  -- templates exist, and the series are in the catalogue of this institute only
  assert (select count(*) from whatsapp_templates) = 6;
end $$;

\echo '=== 11.3 a second call changes nothing, and other institutes are untouched'
do $$
declare
  tc uuid := '00000000-0000-7000-8000-00000000d3a3'; adm uuid := '00000000-0000-7000-8000-00000000d3b3';
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  r record; n_students bigint; n_payments bigint; n_leads bigint; before_a bigint; before_b bigint;
begin
  perform set_config('app.tenant_id', tc::text, true);
  select count(*) into n_students from users where role = 'Student';
  select count(*) into n_payments from payments;
  select count(*) into n_leads from leads;

  select * into r from fn_seed_demo_data(tc, adm, (now() at time zone 'Asia/Kolkata')::date);
  assert r.code = 'already_seeded' and r.students = 0 and r.batches = 0 and r.leads = 0 and r.payments = 0 and r.tests = 0, r::text;
  assert (select count(*) from users where role = 'Student') = n_students and (select count(*) from payments) = n_payments and (select count(*) from leads) = n_leads;

  select * into r from fn_seed_demo_data(tc, adm, (now() at time zone 'Asia/Kolkata')::date + 27);
  assert r.code = 'already_seeded', 'a later day changes nothing either';

  -- the other institutes saw none of it
  perform set_config('app.tenant_id', ta::text, true);
  assert (select count(*) from users where email like 'demo.student%') = 0, 'kota has none of the demo students';
  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from users where email like 'demo.student%') = 0;
  assert (select count(*) from whatsapp_templates where name = 'Fee reminder') <= 1;
end $$;

\echo '=== 11.4 an institute that already has a batch is left alone, and one without staff is refused'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  td uuid := '00000000-0000-7000-8000-00000000d3a4'; ad uuid := '00000000-0000-7000-8000-00000000d3b4';
  r record; before_students bigint;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select count(*) into before_students from users where role = 'Student';
  select * into r from fn_seed_demo_data(ta, u, (now() at time zone 'Asia/Kolkata')::date);
  assert r.code = 'already_seeded', 'kota already has batches from the CRM tests: ' || r::text;
  assert (select count(*) from users where role = 'Student') = before_students;

  -- an institute with no admin user and no counsellor
  perform set_config('app.platform', 'on', true);
  perform 1 from fn_tenants_create(td,'empty-test','Empty Test','Empty Pvt','active','growth','i@e.in',null,'1 Rd',null,'Pune','27','411001',false,null,null,ad,'empty.admin@example.com','empty.admin@example.com','Empty Admin');
  perform set_config('app.platform', 'off', true);
  perform set_config('app.tenant_id', td::text, true);
  select * into r from fn_seed_demo_data(td, gen_random_uuid(), (now() at time zone 'Asia/Kolkata')::date);
  assert r.code = 'no_staff', r::text;
  assert (select count(*) from batches) = 0 and (select count(*) from users where role = 'Student') = 0, 'nothing was made';

  -- the demo addresses belong to the first institute, so a second one gets nothing and keeps nothing
  select * into r from fn_seed_demo_data(td, ad, (now() at time zone 'Asia/Kolkata')::date);
  assert r.code = 'email_taken', r::text;
  assert (select count(*) from batches) = 0 and (select count(*) from users where role = 'Student') = 0 and (select count(*) from leads) = 0, 'it was all undone';

  -- once those addresses are free the admin looks after the leads
  perform set_config('app.platform', 'on', true);
  update users set email = 'moved.' || email, email_key = 'moved.' || email_key where tenant_id = '00000000-0000-7000-8000-00000000d3a3' and role = 'Student';
  perform set_config('app.platform', 'off', true);
  select * into r from fn_seed_demo_data(td, ad, (now() at time zone 'Asia/Kolkata')::date);
  assert r.code = 'ok' and r.leads = 9 and r.tests = 0, 'no sample questions, so no test: ' || r::text;
  assert (select count(*) from leads where counsellor_id = ad) = 9;
end $$;

\echo 'SEED OK'

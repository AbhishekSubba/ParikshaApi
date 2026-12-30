\set ON_ERROR_STOP on
\pset pager off
-- Module 6: batches and students, leads and follow-ups, admission, fee plans, payments, GST receipts and refunds.
-- Runs as the application role, after 01_content.sql (the two institutes) and 05_series_tests.sql (the batches it made).
-- Dates are passed in, so "today" never moves under a test. Money amounts are whole rupees unless a test is about paise.

\echo '=== 8.1 fixtures: two counsellors, a published series, three batches'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  e1 uuid := '00000000-0000-7000-8000-000000000801'; e2 uuid := '00000000-0000-7000-8000-000000000802';
  sp uuid := '00000000-0000-7000-8000-000000000811'; sd uuid := '00000000-0000-7000-8000-000000000812';
  ba uuid := '00000000-0000-7000-8000-0000000008a1'; bb uuid := '00000000-0000-7000-8000-0000000008a2';
  bf uuid := '00000000-0000-7000-8000-0000000008a3';
  r record;
begin
  perform set_config('app.tenant_id', ta::text, true);
  perform fn_staff_create(ta,e1,'asha@kota.in','asha@kota.in','Asha Counsellor','Counsellor','Admissions');
  perform fn_staff_create(ta,e2,'ravi@kota.in','ravi@kota.in','Ravi Counsellor','Counsellor','Walk-ins');

  perform fn_series_create(ta,u,sp,'jee-main','jee-main-batch','JEE Batch Series','','',null,1180,1180,12,0);
  assert fn_series_update(ta,u,sp,'JEE Batch Series','','published',null,null);
  perform fn_series_create(ta,u,sd,'jee-main','jee-draft','JEE Draft Series','','',null,1180,1180,12,0);

  assert fn_batches_create(ta,ba,u,'JEE 2027 Morning','jee','Mon-Sat 7-10','Dr. Rao',3,120000,date '2026-12-01',array[sp,sp]) = 'ok';
  assert fn_batches_create(ta,bb,u,'JEE 2027 Evening','jee','Mon-Fri 5-8','Dr. Rao',30,100000,date '2026-12-15',null) = 'ok';
  assert fn_batches_create(ta,bf,u,'Tiny batch','neet','Sat','Ms Iyer',1,50000,date '2026-11-01',null) = 'ok';
  assert fn_batches_create(ta,gen_random_uuid(),u,'jee 2027 morning','jee','','',3,1,current_date,null) = 'duplicate_name', 'names are unique without case';
  assert fn_batches_create(ta,gen_random_uuid(),u,'Ghost series','jee','','',3,1,current_date,array[gen_random_uuid()]) = 'series_not_found';
  assert fn_batches_create(ta,gen_random_uuid(),u,'Draft series','jee','','',3,1,current_date,array[sd]) = 'ok', 'a draft series can be linked';
  perform set_config('app.tenant_id', tb::text, true);
  assert fn_batches_create(tb,gen_random_uuid(),null,'JEE 2027 Morning','jee','','',3,1,current_date,null) = 'ok', 'the same name in another institute is fine';
end $$;

\echo '=== 8.2 batches: list shape, one batch, series, isolation'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  ba uuid := '00000000-0000-7000-8000-0000000008a1';
  sp uuid := '00000000-0000-7000-8000-000000000811';
  r record;
begin
  perform set_config('app.tenant_id', ta::text, true);
  assert (select count(*) from fn_batches_list(ta,null)) = 6, 'three here, the draft-series one, and the two from the series test: ' || (select count(*) from fn_batches_list(ta,null));
  select * into r from fn_batches_list(ta,ba);
  assert r.name = 'JEE 2027 Morning' and r.family = 'jee' and r.seats = 3 and r.seats_filled = 0 and r.fee_per_student = 120000
         and r.starts_on = date '2026-12-01' and r.avg_attendance = 0 and r.avg_percentile = 0 and r.teacher_name = 'Dr. Rao', r::text;
  assert (select name from fn_batches_list(ta,null) where starts_on <= date '2026-12-15' order by starts_on desc, lower(name) limit 1) = 'JEE 2027 Evening', 'newest start first';
  assert (select count(*) from fn_batches_series(ta,array[ba])) = 1, 'the series was linked once, not twice';
  assert (select name from fn_batches_series(ta,array[ba])) = 'JEE Batch Series';
  assert (select count(*) from fn_batches_list(tb,ba)) = 0, 'another institute does not see it';
  assert (select count(*) from fn_batches_series(tb,array[ba])) = 0;
  assert fn_batch_exists(ta,ba) and not fn_batch_exists(tb,ba) and not fn_batch_exists(ta,gen_random_uuid());
end $$;

\echo '=== 8.3 adding students to a batch: moves, series, seats, all or nothing'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  ba uuid := '00000000-0000-7000-8000-0000000008a1'; bb uuid := '00000000-0000-7000-8000-0000000008a2';
  bf uuid := '00000000-0000-7000-8000-0000000008a3';
  sp uuid := '00000000-0000-7000-8000-000000000811';
  s1 uuid := '00000000-0000-7000-8000-000000000821'; s2 uuid := '00000000-0000-7000-8000-000000000822';
  s3 uuid := '00000000-0000-7000-8000-000000000823'; s4 uuid := '00000000-0000-7000-8000-000000000824';
  other uuid := '00000000-0000-7000-8000-000000000829';
  r record; n integer;
begin
  perform set_config('app.tenant_id', ta::text, true);
  perform fn_students_create(ta,s1,'zed1@kota.in','zed1@kota.in','Zed One','9000000001','Kota');
  perform fn_students_create(ta,s2,'zed2@kota.in','zed2@kota.in','Zed Two','9000000002','Kota');
  perform fn_students_create(ta,s3,'zed3@kota.in','zed3@kota.in','Zed Three','9000000003','Pune');
  perform fn_students_create(ta,s4,'zed4@kota.in','zed4@kota.in','Zed Four','9000000004',null);

  select count(*) into n from fn_batches_add_students(ta,u,ba,array[s1,s2,s1]) where outcome = 'added';
  assert n = 2, 'a repeated id is added once';
  assert (select seats_filled from fn_batches_list(ta,ba)) = 2;
  assert (select count(*) from fn_batches_add_students(ta,u,ba,array[s1])) = 1 and (select outcome from fn_batches_add_students(ta,u,ba,array[s1])) = 'already';
  assert (select outcome from fn_batches_add_students(ta,u,ba,array[gen_random_uuid()])) = 'not_found', 'not a student';
  assert (select outcome from fn_batches_add_students(ta,u,gen_random_uuid(),array[s3])) = 'batch_not_found';
  assert (select outcome from fn_batches_add_students(tb,u,ba,array[s3])) = 'batch_not_found', 'another institute cannot use the batch';

  -- the batch series came with the student, for the validity of the series, with the source "batch"
  select * into r from series_subscriptions where student_id = s1 and series_id = sp;
  assert r.source = 'batch' and r.status = 'active' and r.amount_paid = 0 and r.valid_until > now() + interval '11 months', r::text;

  -- three seats: one left. Two new students do not fit, and nobody is added.
  select count(*) into n from fn_batches_add_students(ta,u,ba,array[s3,s4]) where outcome = 'batch_full' and student_id is null;
  assert n = 1;
  assert (select seats_filled from fn_batches_list(ta,ba)) = 2, 'nothing was added';
  assert (select outcome from fn_batches_add_students(ta,u,ba,array[s3])) = 'added';
  assert (select seats_filled from fn_batches_list(ta,ba)) = 3;

  -- a student is in one batch at a time: joining another batch moves them, and the old row keeps its history
  assert (select outcome from fn_batches_add_students(ta,u,bb,array[s1])) = 'added';
  assert (select seats_filled from fn_batches_list(ta,ba)) = 2 and (select seats_filled from fn_batches_list(ta,bb)) = 1;
  assert (select count(*) from batch_students where student_id = s1) = 2 and (select count(*) from batch_students where student_id = s1 and left_on is null) = 1;
  assert fn_student_batch_name(ta,s1) = 'JEE 2027 Evening' and fn_student_batch_name(ta,s4) is null;
  assert (select count(*) from fn_batch_students(ta,bb)) = 1;
  assert (select count(*) from fn_batch_mates(ta,s2)) = 2, 'Zed Two and Zed Three share the morning batch';
  assert (select count(*) from fn_batch_mates(ta,s4)) = 0, 'a student with no batch has no mates';
  assert (select count(*) from fn_batches_recent_students(ta,ba,10)) = 2;
  assert (select count(*) from fn_batches_recent_students(ta,ba,1)) = 1;

  -- the leaderboard scope and test access now see batches
  assert (select count(*) from fn_results_scope_students(ta,s2,'my-batch')) = 2;
  select count(*) into n from fn_batches_add_students(ta,u,bf,array[s4]) where outcome = 'added';
  assert n = 1;
end $$;

\echo '=== 8.4 adding a student: account, batch, series, and the refusals'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  ba uuid := '00000000-0000-7000-8000-0000000008a1'; bf uuid := '00000000-0000-7000-8000-0000000008a3';
  bb uuid := '00000000-0000-7000-8000-0000000008a2';
  sp uuid := '00000000-0000-7000-8000-000000000811';
  n1 uuid := '00000000-0000-7000-8000-000000000831'; n2 uuid := '00000000-0000-7000-8000-000000000832';
  n3 uuid := '00000000-0000-7000-8000-000000000833'; n4 uuid := '00000000-0000-7000-8000-000000000834';
begin
  perform set_config('app.tenant_id', ta::text, true);
  assert fn_students_add(ta,u,n1,'new1@kota.in','new1@kota.in','New One','9100000001','Kota',bb,array[sp]) = 'ok';
  assert fn_student_batch_name(ta,n1) = 'JEE 2027 Evening';
  assert exists (select 1 from series_subscriptions where student_id = n1 and series_id = sp and source in ('manual','batch'));
  assert (select status from users where id = n1) = 'invited' and (select role from users where id = n1) = 'Student';

  assert fn_students_add(ta,u,n2,'NEW1@kota.in','new1@kota.in','Same Mail','','',null,null) = 'duplicate_email';
  assert not exists (select 1 from users where id = n2), 'nothing was left behind';
  assert fn_students_add(ta,u,n2,'t1@kota.in','t1@kota.in','Teacher Mail','','',null,null) = 'duplicate_email', 'a staff email is taken too';
  assert fn_students_add(ta,u,n2,'new2@kota.in','new2@kota.in','New Two','','',gen_random_uuid(),null) = 'batch_not_found';
  assert not exists (select 1 from users where id = n2);
  assert fn_students_add(ta,u,n2,'new2@kota.in','new2@kota.in','New Two','','',bf,null) = 'batch_full';
  assert not exists (select 1 from users where id = n2), 'a full batch leaves no account';
  assert fn_students_add(ta,u,n2,'new2@kota.in','new2@kota.in','New Two','','',null,array[gen_random_uuid()]) = 'series_not_found';
  assert fn_students_add(ta,u,n3,'new3@kota.in','new3@kota.in','New Three','','',null,null) = 'ok';
  assert fn_student_batch_name(ta,n3) is null;
  assert (select phone from users where id = n3) is null or (select phone from users where id = n3) = '';
end $$;

\echo '=== 8.5 the students table: filters, search, sort, paging, totals, cities'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  ba uuid := '00000000-0000-7000-8000-0000000008a1'; bb uuid := '00000000-0000-7000-8000-0000000008a2';
  sp uuid := '00000000-0000-7000-8000-000000000811';
  s2 uuid := '00000000-0000-7000-8000-000000000822'; s1 uuid := '00000000-0000-7000-8000-000000000821';
  r record; n integer;
begin
  perform set_config('app.tenant_id', ta::text, true);
  -- the results test (07) has five students too, so count only the ones this file made
  assert (select count(*) from fn_students_list(ta,ba,null,null,null,null,'name',false,0,10)) = 2, 'two in the morning batch';
  select * into r from fn_students_list(ta,ba,null,null,null,null,'name',false,0,10);
  assert r.full_name = 'Zed Three' or r.full_name = 'Zed Two', r::text;
  select * into r from fn_students_list(ta,null,null,null,null,'zed two','name',false,0,10);
  assert r.total = 1 and r.id = s2 and r.batch_name = 'JEE 2027 Morning' and r.email = 'zed2@kota.in' and r.phone = '9000000002' and r.city = 'Kota'
         and r.status = 'invited' and r.tests_taken = 0 and r.avg_percentile is null and cardinality(r.series_names) = 1, r::text;
  assert (select count(*) from fn_students_list(ta,null,sp,null,null,null,'name',false,0,50)) >= 3, 'filter by series';
  assert (select count(*) from fn_students_list(ta,null,null,' kota ',null,'zed','name',false,0,50)) = 2, 'city without case and spaces';
  assert (select count(*) from fn_students_list(ta,null,null,null,'inactive',null,'name',false,0,50)) = 0;
  assert (select count(*) from fn_students_list(ta,null,null,null,'invited','zed','name',false,0,50)) = 4;
  assert (select count(*) from fn_students_list(ta,null,null,null,null,'ZED1@','name',false,0,50)) = 1, 'search finds the email';

  select * into r from fn_students_list(ta,null,null,null,null,'zed','name',false,0,2);
  assert r.total = 4 and r.full_name = 'Zed Four', 'sorted by name, total counts all four: ' || r::text;
  assert (select count(*) from fn_students_list(ta,null,null,null,null,'zed','name',false,0,2)) = 2;
  select * into r from fn_students_list(ta,null,null,null,null,'zed','name',false,2,2) limit 1;
  assert r.full_name = 'Zed Three', 'second page starts with the third name: ' || r::text;
  select * into r from fn_students_list(ta,null,null,null,null,'zed','name',true,0,1);
  assert r.full_name = 'Zed Two', 'descending';
  assert (select count(*) from fn_students_list(ta,null,null,null,null,'zed','nonsense',false,0,null)) = 4, 'unknown sort falls back; no limit returns all';
  assert (select count(*) from fn_students_list(ta,null,null,null,null,'zed','city',true,0,null)) = 4;
  assert (select count(*) from fn_students_list(ta,null,null,null,null,'zed','testsTaken',true,0,null)) = 4;
  assert (select count(*) from fn_students_list(ta,null,null,null,null,'zed','avgPercentile',false,0,null)) = 4;
  assert (select count(*) from fn_students_list(ta,null,null,null,null,'zed','lastActiveAt',true,0,null)) = 4;
  assert (select count(*) from fn_students_list(tb,null,null,null,null,'zed','name',false,0,null)) = 0, 'another institute';

  select * into r from fn_students_totals(ta);
  assert r.students >= 9 and r.active_last_7_days = 0, r::text;
  assert (select count(*) from fn_students_cities(ta) where city = 'Kota') = 1, 'Kota once, however it was typed';
  assert (select count(*) from fn_students_cities(ta) where lower(city) = 'kota') = 1;
  update users set status = 'disabled' where id = s1;
  assert (select status from fn_students_list(ta,null,null,null,null,'zed one','name',false,0,5)) = 'inactive', 'a disabled account is inactive';
  update users set status = 'invited' where id = s1;
end $$;

\echo '=== 8.6 leads: create, the refusals, the timeline, list filters, get'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  e1 uuid := '00000000-0000-7000-8000-000000000801'; e2 uuid := '00000000-0000-7000-8000-000000000802';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  l1 uuid := '00000000-0000-7000-8000-0000000008c1'; l2 uuid := '00000000-0000-7000-8000-0000000008c2';
  l3 uuid := '00000000-0000-7000-8000-0000000008c3'; l4 uuid := '00000000-0000-7000-8000-0000000008c4';
  r record; n integer; due timestamptz := now() + interval '2 days';
begin
  perform set_config('app.tenant_id', ta::text, true);
  select * into r from fn_leads_create(ta,l1,e1,'Asha Counsellor','Rohan Mehta','9876543210','rohan@gmail.com','rohan@gmail.com','Pune','Mr Mehta',
                                       'jee-main',2028,'class-11','instagram',null,'Morning',e1,120000,40000,3,true,due);
  assert r.code = 'ok', r::text;
  select * into r from fn_leads_create(ta,l2,e1,'Asha Counsellor','Meera Das','9811122233',null,null,'Delhi',null,'neet-ug',2027,'dropper','referral','Mrs Rao',null,e2,95000,95000,1,false,null);
  assert r.code = 'ok', r::text;
  select * into r from fn_leads_create(ta,l3,e2,'Ravi Counsellor','Faisal Ansari','9700011122',null,null,'Patna',null,'ssc-cgl',null,'graduate','walk-in',null,null,e2,18000,6000,3,true,null);
  assert r.code = 'ok', r::text;

  select * into r from fn_leads_create(ta,l4,e1,'Asha Counsellor','Rohan Again','9876543210',null,null,'','','jee-main',2028,'class-11','website',null,null,e1,1000,1000,1,false,null);
  assert r.code = 'duplicate_phone' and r.other_name = 'Rohan Mehta', 'the same number cannot be a second lead: ' || r::text;
  perform set_config('app.tenant_id', tb::text, true);
  assert (select code from fn_leads_create(tb,gen_random_uuid(),'00000000-0000-7000-8000-0000000000b2','Pune Admin','Pune Lead','9876543210',null,null,'','','jee-main',2028,'class-11','website',null,null,'00000000-0000-7000-8000-0000000000b2',1000,1000,1,false,null)) = 'ok',
         'another institute may have the same number';
  perform set_config('app.tenant_id', ta::text, true);
  assert (select code from fn_leads_create(ta,gen_random_uuid(),e1,'x','Bad Exam','9000000099',null,null,'','','no-such-exam',2028,'class-11','website',null,null,e1,1000,1000,1,false,null)) = 'unknown_exam';
  assert (select code from fn_leads_create(ta,gen_random_uuid(),e1,'x','No Counsellor','9000000098',null,null,'','','jee-main',2028,'class-11','website',null,null,'00000000-0000-7000-8000-0000000000c1',1000,1000,1,false,null)) = 'counsellor_not_found', 'a teacher cannot own a lead';
  assert (select code from fn_leads_create(ta,gen_random_uuid(),e1,'x','Other Counsellor','9000000097',null,null,'','','jee-main',2028,'class-11','website',null,null,gen_random_uuid(),1000,1000,1,false,null)) = 'counsellor_not_found';

  -- the timeline: created, then the first call booked
  assert (select count(*) from fn_leads_events(ta,l1)) = 2;
  select * into r from fn_leads_events(ta,l1) where code = 'created';
  assert r.params::jsonb = '{"source":"instagram"}'::jsonb and r.by_name = 'Asha Counsellor', r::text;
  select * into r from fn_leads_events(ta,l2) where code = 'created';
  assert r.params::jsonb = '{"source":"referral","referredBy":"Mrs Rao"}'::jsonb, r::text;
  assert (select count(*) from fn_leads_events(ta,l2)) = 1, 'no follow-up time, no follow-up';

  -- list: all of them, newest first, with the next follow-up of open leads
  select count(*) into n from fn_leads_list(ta,null,null,null,null,null);
  assert n = 3, 'three leads: ' || n;
  select * into r from fn_leads_list(ta,null,null,null,null,null) where id = l1;
  assert r.name = 'Rohan Mehta' and r.phone = '9876543210' and r.exam_code = 'jee-main' and r.family = 'jee' and r.target_year = 2028 and r.level = 'class-11'
         and r.source = 'instagram' and r.stage = 'new' and r.course_fee = 120000 and r.scholarship_percent = 0 and r.admission_payment = 40000
         and r.instalment_count = 3 and r.counsellor_name = 'Asha Counsellor' and r.next_follow_up_at = due and r.lost_reason is null, r::text;
  assert (select target_year from fn_leads_list(ta,null,null,null,null,null) where id = l3) is null, 'SSC has no year';
  assert (select count(*) from fn_leads_list(ta,'ROHAN',null,null,null,null)) = 1, 'name search ignores case';
  assert (select count(*) from fn_leads_list(ta,null,'8765',null,null,null)) = 1, 'digits inside the number';
  assert (select count(*) from fn_leads_list(ta,'%',null,null,null,null)) = 0, 'a percent sign is not a wildcard';
  assert (select count(*) from fn_leads_list(ta,null,null,e2,null,null)) = 2, 'counsellor filter';
  assert (select count(*) from fn_leads_list(ta,null,null,null,'neet',null)) = 1, 'family filter';
  assert (select count(*) from fn_leads_list(ta,null,null,null,null,'walk-in')) = 1, 'source filter';
  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from fn_leads_list(tb,null,null,null,null,null)) = 1, 'another institute sees only its own lead';
  perform set_config('app.tenant_id', ta::text, true);

  select * into r from fn_leads_get(ta,l1);
  assert r.email = 'rohan@gmail.com' and r.city = 'Pune' and r.parent_name = 'Mr Mehta' and r.preferred_batch = 'Morning' and r.whatsapp_opt_in and r.referred_by is null
         and r.admitted_student_id is null, r::text;
  assert (select referred_by from fn_leads_get(ta,l2)) = 'Mrs Rao' and not (select whatsapp_opt_in from fn_leads_get(ta,l2));
  assert (select count(*) from fn_leads_get(tb,l1)) = 0 and (select count(*) from fn_leads_get(ta,gen_random_uuid())) = 0;
  assert (select count(*) from fn_counsellors_list(ta)) = 3, 'the two counsellors and the admin';
  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from fn_counsellors_list(tb)) = 1;
  perform set_config('app.tenant_id', ta::text, true);
end $$;

\echo '=== 8.7 a phone number is personal data: every reveal is written down'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1';
  e1 uuid := '00000000-0000-7000-8000-000000000801';
  l1 uuid := '00000000-0000-7000-8000-0000000008c1';
begin
  perform set_config('app.tenant_id', ta::text, true);
  assert fn_leads_reveal_phone(ta,l1,e1) = '9876543210';
  assert fn_leads_reveal_phone(ta,l1,e1) = '9876543210';
  assert (select count(*) from lead_phone_reveals where lead_id = l1 and user_id = e1) = 2;
  assert fn_leads_reveal_phone(ta,gen_random_uuid(),e1) is null;
  assert (select count(*) from lead_phone_reveals) = 2, 'a lead that is not found writes nothing';
  assert fn_leads_reveal_phone('00000000-0000-7000-8000-0000000000a2',l1,e1) is null, 'another institute';
end $$;

\echo '=== 8.8 moving a lead, the quote, notes and calls'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1';
  e1 uuid := '00000000-0000-7000-8000-000000000801';
  l1 uuid := '00000000-0000-7000-8000-0000000008c1'; l2 uuid := '00000000-0000-7000-8000-0000000008c2';
  l3 uuid := '00000000-0000-7000-8000-0000000008c3';
  r record;
begin
  perform set_config('app.tenant_id', ta::text, true);
  assert fn_leads_move(ta,l1,e1,'Asha Counsellor','contacted',null,null) = 'ok';
  select * into r from fn_leads_events(ta,l1) where code = 'stage-changed';
  assert r.params::jsonb = '{"from":"new","to":"contacted"}'::jsonb, r::text;
  assert fn_leads_move(ta,l1,e1,'Asha Counsellor','contacted',null,null) = 'ok';
  assert (select count(*) from fn_leads_events(ta,l1) where code = 'stage-changed') = 1, 'same stage writes nothing';
  assert fn_leads_move(ta,l1,e1,'Asha Counsellor','admitted',null,null) = 'use_admit';
  assert fn_leads_move(ta,gen_random_uuid(),e1,'x','contacted',null,null) = 'not_found';
  assert fn_leads_move('00000000-0000-7000-8000-0000000000a2',l1,e1,'x','contacted',null,null) = 'not_found';

  assert fn_leads_move(ta,l3,e1,'Asha Counsellor','lost','fees-too-high','  Wanted half the fee  ') = 'ok';
  select * into r from fn_leads_list(ta,null,null,null,null,null) where id = l3;
  assert r.stage = 'lost' and r.lost_reason = 'fees-too-high' and r.lost_note = 'Wanted half the fee' and r.next_follow_up_at is null, r::text;
  select * into r from fn_leads_events(ta,l3) where code = 'stage-changed';
  assert r.params::jsonb = '{"from":"new","to":"lost","reason":"fees-too-high"}'::jsonb and r.body = 'Wanted half the fee', r::text;
  assert fn_leads_move(ta,l3,e1,'Asha Counsellor','negotiation',null,null) = 'ok', 'a lost lead can be reopened';
  select * into r from fn_leads_list(ta,null,null,null,null,null) where id = l3;
  assert r.stage = 'negotiation' and r.lost_reason is null and r.lost_note is null, r::text;

  assert fn_leads_update_quote(ta,l1,e1,'Asha Counsellor',120000,10,30000,4,108000) = 'ok';
  select * into r from fn_leads_get(ta,l1);
  assert r.course_fee = 120000 and r.scholarship_percent = 10 and r.admission_payment = 30000 and r.instalment_count = 4, r::text;
  select * into r from fn_leads_events(ta,l1) where code = 'quote-updated';
  assert r.params::jsonb = '{"payable":108000}'::jsonb, r::text;
  assert fn_leads_update_quote(ta,gen_random_uuid(),e1,'x',1000,0,1000,1,1000) = 'not_found';

  select * into r from fn_leads_add_event(ta,l1,e1,'Asha Counsellor','note','{}'::jsonb,'Parents will visit on Saturday.');
  assert r.code = 'note' and r.body = 'Parents will visit on Saturday.' and r.by_name = 'Asha Counsellor' and r.params::jsonb = '{}'::jsonb, r::text;
  select * into r from fn_leads_add_event(ta,l1,e1,'Asha Counsellor','call','{"outcome":"spoke","minutes":7}'::jsonb,'Spoke to the father.');
  assert r.params::jsonb = '{"outcome":"spoke","minutes":7}'::jsonb;
  assert (select count(*) from fn_leads_add_event(ta,gen_random_uuid(),e1,'x','note','{}'::jsonb,'lost')) = 0;
  assert (select code from fn_leads_events(ta,l1) limit 1) in ('call', 'note'), 'newest first';
end $$;

\echo '=== 8.9 follow-ups: book, closed leads, done, the week, what needs attention'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  e1 uuid := '00000000-0000-7000-8000-000000000801'; e2 uuid := '00000000-0000-7000-8000-000000000802';
  l1 uuid := '00000000-0000-7000-8000-0000000008c1'; l2 uuid := '00000000-0000-7000-8000-0000000008c2';
  l3 uuid := '00000000-0000-7000-8000-0000000008c3';
  r record; f_late uuid; f_today uuid; f_week uuid; base timestamptz := date_trunc('day', now()) + interval '9 hours';
begin
  perform set_config('app.tenant_id', ta::text, true);
  select * into r from fn_follow_ups_schedule(ta,l2,e1,'Asha Counsellor','call', now() - interval '2 days', 'Ask about the Delhi batch');
  assert r.code = 'ok' and r.id is not null; f_late := r.id;
  select * into r from fn_follow_ups_schedule(ta,l2,e1,'Asha Counsellor','chat', now() + interval '1 minute', '  ');
  assert r.code = 'ok'; f_today := r.id;
  select * into r from fn_follow_ups_schedule(ta,l1,e1,'Asha Counsellor','demo-class', now() + interval '5 days', 'Demo');
  assert r.code = 'ok'; f_week := r.id;
  assert (select code from fn_follow_ups_schedule(ta,gen_random_uuid(),e1,'x','call',now(),'')) = 'lead_not_found';
  assert (select code from fn_follow_ups_schedule(tb,l1,e1,'x','call',now(),'')) = 'lead_not_found', 'another institute';

  select * into r from fn_follow_ups_list(ta,f_late,null,false,null,null,null,null);
  assert r.lead_name = 'Meera Das' and r.exam_code = 'neet-ug' and r.family = 'neet' and r.kind = 'call' and r.note = 'Ask about the Delhi batch'
         and not r.done and r.done_at is null and r.counsellor_name = 'Ravi Counsellor', 'the counsellor is the lead''s counsellor: ' || r::text;
  assert (select note from fn_follow_ups_list(ta,f_today,null,false,null,null,null,null)) = '', 'a blank note is empty';
  assert (select count(*) from fn_follow_ups_list(ta,null,l2,true,null,null,null,null)) = 2;
  assert (select id from fn_follow_ups_list(ta,null,l2,true,null,null,null,null) limit 1) = f_late, 'oldest first';
  assert (select count(*) from fn_follow_ups_list(ta,null,null,false,now() - interval '3 days', now() + interval '3 days',null,null)) = 3, 'the window: the late one, the one in a minute, and the call booked when the lead was made';
  assert (select count(*) from fn_follow_ups_list(ta,null,null,false,null,null,now() + interval '1 hour',null)) = 2, 'open and due before: the late one and the one in a minute';
  assert (select count(*) from fn_follow_ups_list(ta,null,null,false,null,null,now() + interval '1 hour',e1)) = 0, 'Ravi owns Meera, not Asha';
  assert (select count(*) from fn_follow_ups_list(ta,null,null,false,null,null,now() + interval '1 hour',e2)) = 2;

  assert fn_follow_ups_done(ta,f_late,e1,'Asha Counsellor');
  assert fn_follow_ups_done(ta,f_late,e1,'Asha Counsellor'), 'twice is fine';
  assert (select count(*) from lead_events where lead_id = l2 and code = 'follow-up-done') = 1, 'and is written once';
  assert (select done and done_at is not null from fn_follow_ups_list(ta,f_late,null,false,null,null,null,null));
  assert (select count(*) from fn_follow_ups_list(ta,null,null,false,null,null,now() + interval '1 hour',null)) = 1, 'a done follow-up is no longer due';
  assert not fn_follow_ups_done(ta,gen_random_uuid(),e1,'x');
  assert not fn_follow_ups_done(tb,f_today,e1,'x'), 'another institute';

  -- the lead's next follow-up is the nearest open one
  assert (select next_follow_up_at from fn_leads_get(ta,l2)) between now() and now() + interval '2 minutes';

  -- a lead that is lost has nothing to follow up. Its open follow-ups are hidden, its done ones stay.
  assert fn_leads_move(ta,l2,e1,'Asha Counsellor','lost','not-interested',null) = 'ok';
  assert (select code from fn_follow_ups_schedule(ta,l2,e1,'x','call',now() + interval '1 day','')) = 'lead_closed';
  assert (select count(*) from fn_follow_ups_list(ta,null,l2,false,null,null,null,null)) = 1, 'only the done one';
  assert (select next_follow_up_at from fn_leads_get(ta,l2)) is null;
  assert fn_leads_move(ta,l2,e1,'Asha Counsellor','new',null,null) = 'ok';
end $$;

\echo '=== 8.10 admitting a lead: account, batch, fee plan, and the refusals'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1'; e1 uuid := '00000000-0000-7000-8000-000000000801';
  l1 uuid := '00000000-0000-7000-8000-0000000008c1'; l3 uuid := '00000000-0000-7000-8000-0000000008c3';
  l5 uuid := '00000000-0000-7000-8000-0000000008c5'; l6 uuid := '00000000-0000-7000-8000-0000000008c6';
  l7 uuid := '00000000-0000-7000-8000-0000000008c7'; l8 uuid := '00000000-0000-7000-8000-0000000008c8';
  l9 uuid := '00000000-0000-7000-8000-0000000008c9'; l10 uuid := '00000000-0000-7000-8000-0000000008ca';
  bt uuid := '00000000-0000-7000-8000-0000000008a4'; bu uuid := '00000000-0000-7000-8000-0000000008a5';
  s5 uuid := '00000000-0000-7000-8000-000000000851'; s6 uuid := '00000000-0000-7000-8000-000000000852';
  s7 uuid := '00000000-0000-7000-8000-000000000853'; s8 uuid := '00000000-0000-7000-8000-000000000854';
  n1 uuid := '00000000-0000-7000-8000-000000000831';
  sched jsonb; r record; tb_mail text;
begin
  perform set_config('app.tenant_id', tb::text, true);
  select email_key into tb_mail from users where id = '00000000-0000-7000-8000-0000000000b2';
  perform set_config('app.tenant_id', ta::text, true);
  assert tb_mail is not null;

  perform fn_batches_create(ta,bt,u,'Admit batch','jee','','',5,0,current_date,null);
  perform fn_batches_create(ta,bu,u,'One seat','jee','','',1,0,current_date,null);

  perform fn_leads_create(ta,l5,e1,'Asha Counsellor','Isha Verma','9600000005','isha@gmail.com','isha@gmail.com','Jaipur',null,'jee-main',2027,'class-12','website',null,null,e1,50000,50000,1,true,null);
  perform fn_leads_create(ta,l6,e1,'Asha Counsellor','Tarun Goyal','9600000006','tarun@gmail.com','tarun@gmail.com','Kota',null,'jee-main',2027,'class-12','website',null,null,e1,30000,30000,1,true,null);
  perform fn_leads_create(ta,l7,e1,'Asha Counsellor','New One Again','9600000007','new1@kota.in','new1@kota.in','Kota',null,'jee-main',2027,'class-12','walk-in',null,null,e1,20000,20000,1,true,null);
  perform fn_leads_create(ta,l8,e1,'Asha Counsellor','Teacher Mail Lead','9600000008','t1@kota.in','t1@kota.in','Kota',null,'jee-main',2027,'class-12','walk-in',null,null,e1,20000,20000,1,true,null);
  perform fn_leads_create(ta,l9,e1,'Asha Counsellor','Other Institute Lead','9600000009',tb_mail,tb_mail,'Kota',null,'jee-main',2027,'class-12','walk-in',null,null,e1,20000,20000,1,true,null);
  perform fn_leads_create(ta,l10,e1,'Asha Counsellor','Third Try','9600000010','new1@kota.in','new1@kota.in','Kota',null,'jee-main',2027,'class-12','walk-in',null,null,e1,20000,20000,1,true,null);

  -- l1: 120000 less 10% = 108000 payable (the quote of 8.8)
  sched := '[{"no":1,"amount":30000,"due_on":"2026-12-05"},{"no":2,"amount":39000,"due_on":"2027-01-05"},{"no":3,"amount":39000,"due_on":"2027-02-05"}]'::jsonb;

  select * into r from fn_leads_admit(ta,gen_random_uuid(),e1,'Asha Counsellor',s5,bt,sched);
  assert r.code = 'not_found', r::text;
  select * into r from fn_leads_admit(ta,l3,e1,'Asha Counsellor',s5,bt,sched);
  assert r.code = 'no_email', 'a lead without a Gmail has nothing to sign in with: ' || r::text;
  select * into r from fn_leads_admit(ta,l1,e1,'Asha Counsellor',s5,bt,'[{"no":1,"amount":30000,"due_on":"2026-12-05"}]'::jsonb);
  assert r.code = 'schedule_mismatch', 'the parts must add up to what is payable: ' || r::text;
  select * into r from fn_leads_admit(ta,l1,e1,'Asha Counsellor',s5,bt,'[]'::jsonb);
  assert r.code = 'schedule_mismatch', 'an empty plan is no plan';
  select * into r from fn_leads_admit(ta,l1,e1,'Asha Counsellor',s5,gen_random_uuid(),sched);
  assert r.code = 'batch_not_found', r::text;
  select * into r from fn_leads_admit(ta,l8,e1,'Asha Counsellor',s8,bt,'[{"no":1,"amount":20000,"due_on":"2026-12-05"}]'::jsonb);
  assert r.code = 'email_taken', 'a teacher''s Gmail is not a student''s: ' || r::text;
  select * into r from fn_leads_admit(ta,l9,e1,'Asha Counsellor',s8,bt,'[{"no":1,"amount":20000,"due_on":"2026-12-05"}]'::jsonb);
  assert r.code = 'email_taken', 'one Gmail, one institute: ' || r::text;
  assert not exists (select 1 from users where id in (s5, s8)) and not exists (select 1 from fee_plans where lead_id in (l1, l8, l9)), 'every refusal left nothing behind';
  assert (select stage from fn_leads_get(ta,l1)) = 'contacted';

  -- the real admission
  select * into r from fn_leads_admit(ta,l1,e1,'Asha Counsellor',s5,bt,sched);
  assert r.code = 'ok' and r.student_id = s5, r::text;
  assert (select role || '/' || status from users where id = s5) = 'Student/invited';
  assert (select email_key from users where id = s5) = 'rohan@gmail.com';
  assert (select target_year || '/' || level || '/' || guardian_name || '/' || lead_id from student_profiles where user_id = s5) = '2028/class-11/Mr Mehta/' || l1::text;
  assert fn_student_batch_name(ta,s5) = 'Admit batch';
  assert (select total_fee || '/' || course_fee || '/' || scholarship_percent from fee_plans where student_id = s5) = '108000.00/120000.00/10.00';
  assert (select count(*) from fee_instalments i join fee_plans p on p.id = i.plan_id where p.student_id = s5) = 3;
  select * into r from fn_leads_get(ta,l1);
  assert r.stage = 'admitted' and r.admitted_student_id = s5 and r.next_follow_up_at is null, r::text;
  assert (select count(*) from fn_follow_ups_list(ta,null,l1,true,null,null,null,null)) = 0, 'an admitted lead has nothing to follow up';
  select * into r from fn_leads_events(ta,l1) where code = 'stage-changed' and params::jsonb ->> 'to' = 'admitted';
  assert r.params::jsonb = '{"from":"contacted","to":"admitted"}'::jsonb, r::text;

  -- once
  select * into r from fn_leads_admit(ta,l1,e1,'Asha Counsellor',gen_random_uuid(),bt,sched);
  assert r.code = 'already_admitted' and r.student_id = s5, r::text;
  assert fn_leads_move(ta,l1,e1,'x','lost','not-interested',null) = 'already_admitted';
  assert fn_leads_update_quote(ta,l1,e1,'x',1,0,1,1,1) = 'already_admitted';
  assert (select count(*) from users where email_key = 'rohan@gmail.com') = 1;

  -- one seat: the first lead takes it, the second finds the batch full and no account is made
  select * into r from fn_leads_admit(ta,l5,e1,'Asha Counsellor',s6,bu,'[{"no":1,"amount":50000,"due_on":"2026-11-20"}]'::jsonb);
  assert r.code = 'ok' and r.student_id = s6, r::text;
  select * into r from fn_leads_admit(ta,l6,e1,'Asha Counsellor',s7,bu,'[{"no":1,"amount":30000,"due_on":"2026-12-20"}]'::jsonb);
  assert r.code = 'batch_full', r::text;
  assert not exists (select 1 from users where id = s7 or email_key = 'tarun@gmail.com') and (select stage from fn_leads_get(ta,l6)) = 'new', 'nothing was saved';

  -- a student the institute already added by hand becomes the lead's student, and keeps the account
  select * into r from fn_leads_admit(ta,l7,e1,'Asha Counsellor',gen_random_uuid(),bt,'[{"no":1,"amount":20000,"due_on":"2026-12-10"}]'::jsonb);
  assert r.code = 'ok' and r.student_id = n1, 'the existing student: ' || r::text;
  assert fn_student_batch_name(ta,n1) = 'Admit batch', 'and moves to the batch they were admitted to';
  select * into r from fn_leads_admit(ta,l10,e1,'Asha Counsellor',gen_random_uuid(),bt,'[{"no":1,"amount":20000,"due_on":"2026-12-10"}]'::jsonb);
  assert r.code = 'has_plan', 'a second plan for the same student is refused: ' || r::text;
end $$;

\echo '=== 8.11 fees: the table, its status, the numbers above it'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  bt uuid := '00000000-0000-7000-8000-0000000008a4';
  s5 uuid := '00000000-0000-7000-8000-000000000851'; s6 uuid := '00000000-0000-7000-8000-000000000852';
  n1 uuid := '00000000-0000-7000-8000-000000000831'; n3 uuid := '00000000-0000-7000-8000-000000000833';
  today date := date '2026-12-05'; r record; n integer;
begin
  perform set_config('app.tenant_id', ta::text, true);
  -- Rohan 108000, first part due today. Isha 50000 due 20 Nov. New One 20000 due 10 Dec.
  select * into r from fn_fees_list(ta,s5,null,null,null,today,0,null);
  assert r.total = 1 and r.status = 'due-soon' and r.next_no = 1 and r.next_amount = 30000 and r.next_due_on = today and r.paid = 0 and r.balance = 108000
         and r.batch_name = 'Admit batch' and r.whatsapp_opt_in, r::text;
  select * into r from fn_fees_list(ta,s6,null,null,null,today,0,null);
  assert r.status = 'overdue' and r.balance = 50000 and r.batch_name = 'One seat', r::text;

  assert (select count(*) from fn_fees_list(ta,null,null,null,null,today,0,null)) = 3;
  assert (select string_agg(student_name, ',' order by status) from fn_fees_list(ta,null,null,'overdue',null,today,0,null)) = 'Isha Verma';
  assert (select student_name from fn_fees_list(ta,null,null,null,null,today,0,null) limit 1) = 'Isha Verma', 'overdue first';
  assert (select count(*) from fn_fees_list(ta,null,bt,null,null,today,0,null)) = 2, 'the batch filter';
  assert (select count(*) from fn_fees_list(ta,null,null,null,'ISHA',today,0,null)) = 1;
  select * into r from fn_fees_list(ta,null,null,null,null,today,1,1);
  assert r.total = 3, 'total is the whole, not the page: ' || r::text;
  assert (select count(*) from fn_fees_list(ta,n3,null,null,null,today,0,null)) = 0, 'a student with no plan is not on the table';

  -- money in: cash against Rohan's plan, spread over the first two instalments
  select * into r from fn_fees_record_payment(ta,s5,u,'00000000-0000-7000-8000-0000000008f1',40000,'cash',today,'  CASH-77 ','first lot');
  assert r.code = 'ok' and r.balance = 68000 and r.receipt_number ~ '^R/2627/[0-9]{6}$', r::text;
  assert (select paid_amount from fee_instalments i join fee_plans p on p.id = i.plan_id where p.student_id = s5 and i.no = 1) = 30000;
  assert (select paid_amount from fee_instalments i join fee_plans p on p.id = i.plan_id where p.student_id = s5 and i.no = 2) = 10000;
  assert (select paid_on from fee_instalments i join fee_plans p on p.id = i.plan_id where p.student_id = s5 and i.no = 1) = today;
  assert (select paid_on from fee_instalments i join fee_plans p on p.id = i.plan_id where p.student_id = s5 and i.no = 2) is null, 'a part-paid instalment has no paid day';
  assert (select count(*) from payment_allocations where payment_id = '00000000-0000-7000-8000-0000000008f1') = 2;
  assert (select reference from payments where id = '00000000-0000-7000-8000-0000000008f1') = 'CASH-77';

  select * into r from fn_fees_record_payment(ta,s5,u,gen_random_uuid(),68000.01,'upi',today,null,null);
  assert r.code = 'exceeds_balance' and r.balance = 68000, r::text;
  assert (select count(*) from payments where student_id = s5) = 1, 'nothing was written';
  select * into r from fn_fees_record_payment(ta,n3,u,gen_random_uuid(),100,'cash',today,null,null);
  assert r.code = 'plan_not_found', r::text;

  select * into r from fn_fees_list(ta,s5,null,null,null,today,0,null);
  assert r.paid = 40000 and r.balance = 68000 and r.next_no = 2 and r.next_amount = 29000 and r.next_due_on = date '2027-01-05' and r.status = 'on-track', r::text;
  assert (select count(*) from fn_fees_list(ta,null,null,null,'R/2627/',today,0,null)) = 1, 'search by receipt number';

  -- the plan page
  select * into r from fn_fees_instalments(ta,s5,today) where no = 1;
  assert r.status = 'paid' and r.paid_on = today and array_length(r.receipt_numbers,1) = 1, r::text;
  select * into r from fn_fees_instalments(ta,s5,today) where no = 2;
  assert r.status = 'upcoming' and r.paid_amount = 10000 and array_length(r.receipt_numbers,1) = 1, r::text;
  select * into r from fn_fees_instalments(ta,s5,today) where no = 3;
  assert r.paid_amount = 0 and r.receipt_numbers = array[]::text[], r::text;
  assert (select status from fn_fees_instalments(ta,s6,today)) = 'overdue';
  assert (select status from fn_fees_instalments(ta,n1,today)) = 'due-soon';
  assert (select count(*) from fn_fees_payments(ta,s5)) = 1 and (select mode from fn_fees_payments(ta,s5)) = 'cash'
         and (select recorded_by from fn_fees_payments(ta,s5)) = (select full_name from users where id = u);

  -- the numbers above the table
  select * into r from fn_fees_summary(ta,today);
  assert r.students_on_plans = 3 and r.collected_this_month = 40000 and r.payments_this_month = 1
         and r.due_this_week = 20000 and r.due_this_week_students = 1
         and r.overdue = 50000 and r.overdue_students = 1 and r.total_balance = 138000, r::text;
  select * into r from fn_fees_summary(ta,date '2027-01-10');
  assert r.collected_this_month = 0 and r.overdue_students = 3, 'in January nothing was collected and all three are late: ' || r::text;

  -- New One pays 20000 in two lots and is paid in full
  select * into r from fn_fees_record_payment(ta,n1,u,gen_random_uuid(),12000,'upi',today,'UPI-1',null);
  assert r.code = 'ok' and r.balance = 8000, r::text;
  select * into r from fn_fees_record_payment(ta,n1,u,'00000000-0000-7000-8000-0000000008f2',8000,'card',today,null,null);
  assert r.code = 'ok' and r.balance = 0, r::text;
  assert (select status from fn_fees_list(ta,n1,null,null,null,today,0,null)) = 'paid-in-full';
  assert (select count(*) from fn_fees_list(ta,null,null,'paid-in-full',null,today,0,null)) = 1;
  assert (select array_length(receipt_numbers,1) from fn_fees_instalments(ta,n1,today)) = 2;
  select count(distinct number) into n from receipts;
  assert n = (select count(*) from receipts), 'receipt numbers never repeat';
end $$;

\echo '=== 8.12 receipts: plain receipt, GST invoice, the split, the numbers, the financial year'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  sp uuid := '00000000-0000-7000-8000-000000000811';
  g0 uuid := '00000000-0000-7000-8000-000000000860'; g1 uuid := '00000000-0000-7000-8000-000000000861';
  g2 uuid := '00000000-0000-7000-8000-000000000862'; g3 uuid := '00000000-0000-7000-8000-000000000863';
  p0 uuid := '00000000-0000-7000-8000-0000000008f3'; p1 uuid := '00000000-0000-7000-8000-0000000008f4';
  p2 uuid := '00000000-0000-7000-8000-0000000008f5'; p3 uuid := '00000000-0000-7000-8000-0000000008f6';
  pid uuid; r record; rr record; before_seq integer; i integer; amt numeric; st uuid;
  at_ts timestamptz := timestamptz '2026-12-05 10:00:00+05:30';
begin
  perform set_config('app.tenant_id', ta::text, true);
  perform fn_students_create(ta,g0,'g0@kota.in','g0@kota.in','Gee Zero','9200000000','Kota');
  perform fn_students_create(ta,g1,'g1@kota.in','g1@kota.in','Gee One','9200000001','Kota');
  perform fn_students_create(ta,g2,'g2@kota.in','g2@kota.in','Gee Two','9200000002','Pune');
  perform fn_students_create(ta,g3,'g3@kota.in','g3@kota.in','Gee Three','9200000003',null);
  update student_profiles set state_code = '08' where user_id = g1;
  update student_profiles set state_code = '27' where user_id = g2;

  -- an institute that is not registered for GST issues plain receipts: no tax is cut out of the amount
  select coalesce(max(seq), 0) into before_seq from receipts where doc_type = 'receipt' and fy = 2026;
  assert fn_payments_create(ta,p0,g0,'series',sp,null,1180,0,1180,'order_p0') = 'ok';
  select * into r from fn_payments_mark_paid(ta,p0,'pay_p0','upi',at_ts);
  assert r.code = 'ok' and r.newly_paid and r.receipt_number = 'R/2627/' || lpad((before_seq + 1)::text, 6, '0'), r::text;
  select * into rr from receipts where payment_id = p0;
  assert rr.doc_type = 'receipt' and rr.total = 1180 and rr.taxable = 1180 and rr.cgst = 0 and rr.sgst = 0 and rr.igst = 0 and rr.gst_rate = 0
         and rr.seller_gstin is null and rr.issued_on = date '2026-12-05' and rr.description like 'Test series: %', rr::text;
  -- and the second call changes nothing
  select * into r from fn_payments_mark_paid(ta,p0,'pay_p0','upi',at_ts);
  assert r.code = 'ok' and not r.newly_paid and r.receipt_number = 'R/2627/' || lpad((before_seq + 1)::text, 6, '0'), r::text;
  assert (select count(*) from receipts where payment_id = p0) = 1;
  assert (select count(*) from fn_receipts_issue(ta,p0)) = 1 and (select receipt_number from fn_receipts_issue(ta,p0)) = 'R/2627/' || lpad((before_seq + 1)::text, 6, '0');

  -- registered for GST: tax invoices, the amount includes 18%
  update tenants set gst_registered = true, gstin = '08ABCDE1234F1Z5', gst_rate = 18 where id = ta;
  assert fn_payments_create(ta,p1,g1,'series',sp,null,1180,0,1180,'order_p1') = 'ok';
  select * into r from fn_payments_mark_paid(ta,p1,'pay_p1','card',at_ts);
  assert r.receipt_number = 'INV/2627/000001', r::text;
  select * into rr from receipts where payment_id = p1;
  assert rr.doc_type = 'tax-invoice' and rr.taxable = 1000 and rr.cgst = 90 and rr.sgst = 90 and rr.igst = 0 and rr.gst_rate = 18
         and rr.place_of_supply = '08' and rr.seller_gstin = '08ABCDE1234F1Z5' and rr.seller_state_code = '08' and rr.sac_code = '999293', 'same state: ' || rr::text;

  assert fn_payments_create(ta,p2,g2,'series',sp,null,1180,0,1180,'order_p2') = 'ok';
  select * into r from fn_payments_mark_paid(ta,p2,'pay_p2','upi',at_ts);
  assert r.receipt_number = 'INV/2627/000002', r::text;
  select * into rr from receipts where payment_id = p2;
  assert rr.taxable = 1000 and rr.cgst = 0 and rr.sgst = 0 and rr.igst = 180 and rr.place_of_supply = '27', 'another state is all integrated tax: ' || rr::text;

  assert fn_payments_create(ta,p3,g3,'series',sp,null,1180,0,1180,'order_p3') = 'ok';
  select * into r from fn_payments_mark_paid(ta,p3,'pay_p3','upi',at_ts);
  select * into rr from receipts where payment_id = p3;
  assert rr.place_of_supply = '08' and rr.cgst = 90 and rr.igst = 0, 'a student with no state is in the institute''s state: ' || rr::text;

  -- odd paise: the parts always add up to what the student paid and the two halves are equal
  for i in 1..40 loop
    amt := round((i * 37.13 + i / 7.0)::numeric, 2);
    st := case when i % 2 = 0 then g1 else g2 end;
    pid := gen_random_uuid();
    assert fn_payments_create(ta,pid,st,'series',sp,null,amt,0,amt,'order_' || i) = 'ok';
    select * into r from fn_payments_mark_paid(ta,pid,'pay_' || i,'upi',at_ts);
    select * into rr from receipts where payment_id = pid;
    assert rr.total = amt and rr.taxable + rr.cgst + rr.sgst + rr.igst = amt, 'parts add up: ' || rr::text;
    assert rr.cgst = rr.sgst, 'halves are equal: ' || rr::text;
    assert abs((rr.total - rr.taxable) - amt * 18 / 118) <= 0.02, 'tax is 18/118 of the amount: ' || rr::text;
    assert (st = g1 and rr.igst = 0) or (st = g2 and rr.cgst = 0), rr::text;
  end loop;
end $$;

\echo '=== 8.13 the financial year, a number is never lost, and nothing is rewritten'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  sp uuid := '00000000-0000-7000-8000-000000000811';
  g1 uuid := '00000000-0000-7000-8000-000000000861'; g2 uuid := '00000000-0000-7000-8000-000000000862';
  p1 uuid := '00000000-0000-7000-8000-0000000008f4';
  pa uuid := gen_random_uuid(); pb uuid := gen_random_uuid(); pc uuid := gen_random_uuid(); pd uuid := gen_random_uuid();
  r record; rr record; seq_before integer; seq_after integer; denied boolean; n integer;
begin
  perform set_config('app.tenant_id', ta::text, true);

  -- 31 March belongs to the old year, 1 April starts the new one with number 1
  perform fn_payments_create(ta,pa,g1,'series',sp,null,1180,0,1180,'order_pa');
  select * into r from fn_payments_mark_paid(ta,pa,'pay_pa','upi',timestamptz '2027-03-31 20:00:00+05:30');
  assert r.receipt_number ~ '^INV/2627/[0-9]{6}$', r::text;
  perform fn_payments_create(ta,pb,g1,'series',sp,null,1180,0,1180,'order_pb');
  select * into r from fn_payments_mark_paid(ta,pb,'pay_pb','upi',timestamptz '2027-03-31 19:00:00Z');
  assert r.receipt_number = 'INV/2728/000001', 'half past midnight on 1 April in India is the new year: ' || r::text;
  assert (select issued_on from receipts where payment_id = pb) = date '2027-04-01';
  perform fn_payments_create(ta,pc,g2,'series',sp,null,1180,0,1180,'order_pc');
  select * into r from fn_payments_mark_paid(ta,pc,'pay_pc','upi',timestamptz '2027-04-01 10:00:00+05:30');
  assert r.receipt_number = 'INV/2728/000002', r::text;
  assert (select fy from receipts where payment_id = pb) = 2027 and (select seq from receipts where payment_id = pb) = 1;

  -- gapless: a payment that is rolled back does not use up a number
  select last_seq into seq_before from receipt_counters where tenant_id = ta and doc_type = 'tax-invoice' and fy = 2027;
  perform fn_payments_create(ta,pd,g2,'series',sp,null,1180,0,1180,'order_pd');
  begin
    perform fn_payments_mark_paid(ta,pd,'pay_pd','upi',timestamptz '2027-04-02 10:00:00+05:30');
    raise exception 'the request failed after the number was taken';
  exception when raise_exception then null;
  end;
  select last_seq into seq_after from receipt_counters where tenant_id = ta and doc_type = 'tax-invoice' and fy = 2027;
  assert seq_after = seq_before, 'the counter went back with the transaction';
  assert (select status from payments where id = pd) = 'created' and not exists (select 1 from receipts where payment_id = pd);
  select * into r from fn_payments_mark_paid(ta,pd,'pay_pd','upi',timestamptz '2027-04-02 10:00:00+05:30');
  assert r.receipt_number = 'INV/2728/000003', 'the next one takes the number that was free: ' || r::text;

  -- each year starts again for each document type and institute; no number is missing or twice
  assert (select count(*) from receipts where doc_type = 'tax-invoice' and fy = 2026) = (select max(seq) from receipts where doc_type = 'tax-invoice' and fy = 2026);
  assert (select min(seq) from receipts where doc_type = 'tax-invoice' and fy = 2026) = 1;
  assert (select count(distinct number) from receipts) = (select count(*) from receipts);

  -- a receipt cannot be changed or removed by the application
  denied := false;
  begin update receipts set total = total + 1 where payment_id = p1; exception when insufficient_privilege then denied := true; end;
  assert denied, 'update on receipts';
  denied := false;
  begin delete from receipts where payment_id = p1; exception when insufficient_privilege then denied := true; end;
  assert denied, 'delete on receipts';
  denied := false;
  begin delete from payments where id = p1; exception when insufficient_privilege then denied := true; end;
  assert denied, 'delete on payments';
  denied := false;
  begin update lead_events set body = 'edited'; exception when insufficient_privilege then denied := true; end;
  assert denied, 'update on lead_events';
  denied := false;
  begin delete from payment_allocations; exception when insufficient_privilege then denied := true; end;
  assert denied, 'delete on payment_allocations';
  denied := false;
  begin update lead_phone_reveals set user_id = user_id; exception when insufficient_privilege then denied := true; end;
  assert denied, 'update on lead_phone_reveals';

  -- reading a receipt: the institute's, and the student's own
  select * into rr from fn_receipts_get(ta,(select id from receipts where payment_id = p1),null);
  assert rr.number = 'INV/2627/000001' and rr.doc_type = 'tax-invoice' and rr.student_name = 'Gee One' and rr.total = 1180 and rr.taxable = 1000
         and rr.mode = 'online' and rr.method = 'card' and rr.related_number is null
         and rr.seller_address like '%' and rr.seller_gstin = '08ABCDE1234F1Z5', rr::text;
  assert (select count(*) from fn_receipts_get(ta,(select id from receipts where payment_id = p1),g1)) = 1;
  assert (select count(*) from fn_receipts_get(ta,(select id from receipts where payment_id = p1),g2)) = 0, 'not another student''s';
  assert (select count(*) from fn_receipts_get(ta,gen_random_uuid(),null)) = 0;
  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from fn_receipts_get(tb,(select id from receipts where payment_id = p1),null)) = 0, 'not another institute''s';
  perform set_config('app.tenant_id', ta::text, true);

  -- the accountant's month: documents and sums by month and type
  select count(*) into n from fn_receipts_gst_summary(ta,date '2026-12-01',date '2027-04-30');
  assert n >= 4, 'plain receipts and invoices in December, invoices in March and April: ' || n;
  assert (select sum(documents) from fn_receipts_gst_summary(ta,date '2026-12-01',date '2027-04-30')) =
         (select count(*) from receipts where issued_on between date '2026-12-01' and date '2027-04-30');
  assert not exists (select 1 from fn_receipts_gst_summary(ta,date '2026-12-01',date '2027-04-30') where total <> taxable + cgst + sgst + igst);
  select * into rr from fn_receipts_gst_summary(ta,date '2027-03-01',date '2027-03-31') where doc_type = 'tax-invoice';
  assert rr.month = '2027-03' and rr.documents = 1 and rr.taxable = 1000 and rr.cgst = 90 and rr.sgst = 90 and rr.total = 1180, rr::text;
  assert not exists (select 1 from fn_receipts_gst_summary(ta,date '2027-05-01',date '2027-05-31'));
end $$;

\echo '=== 8.14 online payments: failed, late success, abandoned, refunds, history, ledger'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  sp uuid := '00000000-0000-7000-8000-000000000811'; sd uuid := '00000000-0000-7000-8000-000000000812';
  h1 uuid := '00000000-0000-7000-8000-000000000871'; h2 uuid := '00000000-0000-7000-8000-000000000872';
  n1 uuid := '00000000-0000-7000-8000-000000000831'; s5 uuid := '00000000-0000-7000-8000-000000000851';
  s6 uuid := '00000000-0000-7000-8000-000000000852';
  q1 uuid := gen_random_uuid(); q2 uuid := gen_random_uuid(); q3 uuid := gen_random_uuid(); q4 uuid := gen_random_uuid();
  q5 uuid := gen_random_uuid(); q6 uuid := gen_random_uuid(); coupon uuid := gen_random_uuid();
  r record; rr record; n integer; sub record;
  at_ts timestamptz := timestamptz '2026-12-05 11:00:00+05:30';
begin
  perform set_config('app.tenant_id', ta::text, true);
  perform fn_students_create(ta,h1,'h1@kota.in','h1@kota.in','Aitch One','9300000001','Kota');
  perform fn_students_create(ta,h2,'h2@kota.in','h2@kota.in','Aitch Two','9300000002','Kota');

  -- the refusals when an order is made
  assert fn_payments_create(ta,gen_random_uuid(),h1,'series',sd,null,1180,0,1180,'order_draft') = 'series_not_found', 'a draft series cannot be bought';
  assert fn_payments_create(ta,gen_random_uuid(),h1,'series',gen_random_uuid(),null,1180,0,1180,'order_none') = 'series_not_found';
  assert fn_payments_create(ta,gen_random_uuid(),h1,'fee',null,null,0,0,100,'order_nofee') = 'plan_not_found';
  assert fn_payments_create(ta,gen_random_uuid(),s5,'fee',null,null,0,0,68000.01,'order_toomuch') = 'exceeds_balance';
  assert not exists (select 1 from payments where razorpay_order_id in ('order_draft','order_none','order_nofee','order_toomuch'));

  -- a student pays for a series with a coupon: they get the series, the coupon is counted
  insert into series_coupons (id, tenant_id, series_id, code, kind, value, max_uses) values (coupon, ta, sp, 'SAVE100', 'amount', 100, 5);
  assert fn_payments_create(ta,q1,h1,'series',sp,coupon,1180,100,1080,'order_q1') = 'ok';
  select * into r from fn_payments_find(ta,null,'order_q1',null);
  assert r.id = q1 and r.status = 'created' and r.kind = 'series' and r.amount = 1080 and r.mode = 'online' and r.refunded_amount = 0, r::text;
  assert (select count(*) from fn_payments_find(ta,q1,null,null)) = 1 and (select count(*) from fn_payments_find(ta,null,'order_nothing',null)) = 0;
  assert not exists (select 1 from series_subscriptions where student_id = h1 and series_id = sp), 'nothing is given before the money is';

  -- fails first, then the money arrives after all (Razorpay can say failed and then captured for the same order)
  assert fn_payments_mark_failed(ta,q1,'Card declined by the bank');
  assert not fn_payments_mark_failed(ta,q1,'again'), 'only a payment that is waiting can fail';
  assert (select status || '/' || failure_reason from payments where id = q1) = 'failed/Card declined by the bank';
  assert (select count(*) from fn_payments_mine(ta,h1) where status = 'failed' and note = 'Card declined by the bank') = 1;
  select * into r from fn_payments_mark_paid(ta,q1,'pay_q1','UPI',at_ts);
  assert r.code = 'ok' and r.newly_paid and r.receipt_number is not null, r::text;
  assert (select failure_reason from payments where id = q1) is null, 'a paid payment has no failure';
  select * into sub from series_subscriptions where student_id = h1 and series_id = sp;
  assert sub.source = 'purchase' and sub.status = 'active' and sub.amount_paid = 1080 and sub.valid_until > now() + interval '11 months' and sub.payment_id = q1, sub::text;
  assert (select used_count from series_coupons where id = coupon) = 1;
  assert not fn_payments_mark_failed(ta,q1,'late failure after paid'), 'a paid payment never goes back';
  assert (select status from payments where id = q1) = 'paid';
  select * into r from fn_payments_mark_paid(ta,q1,'pay_q1','UPI',at_ts);
  assert not r.newly_paid and (select used_count from series_coupons where id = coupon) = 1 and (select count(*) from series_subscriptions where student_id = h1 and series_id = sp) = 1, 'the webhook arriving second changes nothing';
  assert (select status from fn_payments_find(ta,null,null,'pay_q1')) = 'paid';
  select * into r from fn_payments_mark_paid(ta,gen_random_uuid(),'x','UPI',at_ts);
  assert r.code = 'not_found';

  -- abandoned after a day; a late success still lands
  assert fn_payments_create(ta,q2,h2,'series',sp,null,1180,0,1180,'order_q2') = 'ok';
  assert fn_payments_abandon_stale() = 0, 'a fresh order is left alone';
  update payments set created_at = now() - interval '2 days' where id = q2;
  assert fn_payments_abandon_stale() = 1;
  assert (select status from payments where id = q2) = 'abandoned';
  assert fn_payments_abandon_stale() = 0;
  select * into r from fn_payments_mark_paid(ta,q2,'pay_q2','card',at_ts);
  assert r.code = 'ok' and r.newly_paid, 'the money did arrive: ' || r::text;
  assert exists (select 1 from series_subscriptions where student_id = h2 and series_id = sp and status = 'active');

  -- the history a student sees
  select count(*) into n from fn_payments_mine(ta,h1);
  assert n = 1;
  select * into r from fn_payments_mine(ta,h1);
  assert r.title = (select name from test_series where id = sp) and r.amount = 1080 and r.status = 'paid' and r.method = 'UPI' and r.occurred_on = date '2026-12-05'
         and r.series_slug = (select slug from test_series where id = sp) and r.receipt_number is not null, r::text;
  assert (select count(*) from fn_payments_mine(ta,n1)) = 2 and (select count(*) from fn_payments_mine(ta,n1) where title = 'Course fee') = 2;

  -- a refund of a series payment: credit note, the series is taken away, the coupon is counted back
  select * into r from fn_payments_refund(ta,q1,u,'Bought by mistake','rfnd_q1');
  assert r.code = 'ok' and r.credit_note_number ~ '^CN/[0-9]{4}/[0-9]{6}$', r::text;
  assert (select status || '/' || refunded_amount || '/' || razorpay_refund_id from payments where id = q1) = 'refunded/1080.00/rfnd_q1';
  assert (select status from series_subscriptions where student_id = h1 and series_id = sp) = 'revoked';
  assert (select used_count from series_coupons where id = coupon) = 0;
  select * into rr from receipts where payment_id = q1 and doc_type = 'credit-note';
  assert rr.related_receipt_id = (select id from receipts where payment_id = q1 and doc_type <> 'credit-note') and rr.total = 1080
         and rr.taxable + rr.cgst + rr.sgst + rr.igst = 1080 and rr.description like 'Refund of %', rr::text;
  select * into r from fn_payments_refund(ta,q1,u,'Twice','rfnd_q1');
  assert r.code = 'already_refunded' and r.credit_note_number = rr.number, r::text;
  assert (select count(*) from receipts where payment_id = q1) = 2, 'one receipt and one credit note';
  assert (select code from fn_payments_mark_paid(ta,q1,'pay_q1','UPI',at_ts)) = 'refunded', 'a refunded payment cannot be paid again';
  assert (select code from fn_payments_refund(ta,q3,u,'x',null)) = 'not_found';
  assert fn_payments_create(ta,q3,h1,'series',sp,null,1180,0,1180,'order_q3') = 'ok';
  assert (select code from fn_payments_refund(ta,q3,u,'x',null)) = 'not_paid', 'only money that came in can go back';
  select * into r from fn_payments_mine(ta,h1) where id = q1;
  assert r.status = 'refunded' and r.note = 'Bought by mistake', r::text;

  -- and of a fee payment: what it paid on each instalment comes off again
  select * into r from fn_payments_refund(ta,'00000000-0000-7000-8000-0000000008f2',u,'Cheque bounced',null);
  assert r.code = 'ok', r::text;
  assert (select paid_amount from fee_instalments i join fee_plans p on p.id = i.plan_id where p.student_id = n1) = 12000;
  assert (select paid_on from fee_instalments i join fee_plans p on p.id = i.plan_id where p.student_id = n1) is null;
  select * into rr from fn_fees_list(ta,n1,null,null,null,date '2026-12-05',0,null);
  assert rr.paid = 12000 and rr.balance = 8000 and rr.status = 'due-soon', rr::text;
  assert (select count(*) from fn_fees_payments(ta,n1) where status = 'refunded') = 1;
  select * into rr from fn_fees_record_payment(ta,n1,u,gen_random_uuid(),8000,'cash',date '2026-12-05',null,'re-paid');
  assert rr.code = 'ok' and rr.balance = 0, rr::text;

  -- an online fee payment: the order, then the money
  assert fn_payments_create(ta,q4,s6,'fee',null,null,0,0,20000,'order_q4') = 'ok';
  assert (select plan_id from payments where id = q4) = (select id from fee_plans where student_id = s6);
  select * into r from fn_payments_mark_paid(ta,q4,'pay_q4','netbanking',at_ts);
  assert r.code = 'ok' and r.receipt_number is not null, r::text;
  assert (select paid_amount from fee_instalments i join fee_plans p on p.id = i.plan_id where p.student_id = s6) = 20000;
  assert (select count(*) from payment_allocations where payment_id = q4) = 1;
  select * into rr from fn_fees_list(ta,s6,null,null,null,date '2026-12-05',0,null);
  assert rr.paid = 20000 and rr.balance = 30000 and rr.status = 'overdue', rr::text;

  -- the accountant's ledger
  select count(*) into n from fn_payments_ledger(ta,date '2026-12-01',date '2026-12-31',null,null,null,0,null);
  assert n > 5;
  assert (select max(total) from fn_payments_ledger(ta,date '2026-12-01',date '2026-12-31',null,null,null,0,null)) = n, 'total is the whole';
  assert (select count(*) from fn_payments_ledger(ta,date '2026-12-01',date '2026-12-31','fee',null,null,0,null)) = (select count(*) from payments where kind = 'fee' and status in ('paid','refunded') and paid_on between date '2026-12-01' and date '2026-12-31');
  select * into rr from fn_payments_ledger(ta,date '2026-12-01',date '2026-12-31','series','refunded',null,0,null);
  assert rr.payment_id = q1 and rr.credit_note_number is not null and rr.student_name = 'Aitch One' and rr.amount = 1080 and rr.status = 'refunded', rr::text;
  assert (select count(*) from fn_payments_ledger(ta,date '2026-12-01',date '2026-12-31',null,null,'aitch two',0,null)) = 1;
  assert (select count(*) from fn_payments_ledger(ta,date '2026-12-01',date '2026-12-31',null,null,null,0,2)) = 2;
  assert not exists (select 1 from fn_payments_ledger(ta,date '2026-12-01',date '2026-12-31',null,null,null,0,null) where status not in ('paid','refunded'));
  assert (select count(*) from fn_payments_ledger(ta,date '2026-01-01',date '2026-11-30',null,null,null,0,null)) = 0;
end $$;

\echo '=== 8.15 razorpay keys, webhook events, and the two sheet imports'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1'; ub uuid := '00000000-0000-7000-8000-0000000000b2';
  e1 uuid := '00000000-0000-7000-8000-000000000801';
  ba uuid := '00000000-0000-7000-8000-0000000008a1'; bb uuid := '00000000-0000-7000-8000-0000000008a2'; bf uuid := '00000000-0000-7000-8000-0000000008a3';
  j1 uuid := gen_random_uuid(); j2 uuid := gen_random_uuid(); j3 uuid := gen_random_uuid(); j4 uuid := gen_random_uuid();
  i1 uuid := gen_random_uuid(); i2 uuid := gen_random_uuid(); i3 uuid := gen_random_uuid(); i4 uuid := gen_random_uuid();
  r record; n integer; denied boolean;
begin
  perform set_config('app.tenant_id', ta::text, true);

  -- Razorpay keys: the secrets are stored as given (already encrypted), a missing secret keeps the stored one
  assert not exists (select 1 from fn_payment_settings_get(ta));
  assert not fn_payment_settings_save(ta,u,'rzp_test_key1',null,null,1,false,true), 'first save needs both secrets';
  assert not exists (select 1 from fn_payment_settings_get(ta)), 'and writes nothing';
  assert fn_payment_settings_save(ta,u,'rzp_test_key1','\x0a0b0c'::bytea,'\x0d0e'::bytea,1,false,true);
  select * into r from fn_payment_settings_get(ta);
  assert r.razorpay_key_id = 'rzp_test_key1' and r.razorpay_key_secret_enc = '\x0a0b0c'::bytea and r.razorpay_webhook_secret_enc = '\x0d0e'::bytea
         and r.key_version = 1 and not r.is_live and r.enabled, r::text;
  assert fn_payment_settings_save(ta,u,'rzp_live_key2',null,null,1,true,false);
  select * into r from fn_payment_settings_get(ta);
  assert r.razorpay_key_id = 'rzp_live_key2' and r.razorpay_key_secret_enc = '\x0a0b0c'::bytea and r.razorpay_webhook_secret_enc = '\x0d0e'::bytea and r.is_live and not r.enabled, 'secrets kept: ' || r::text;
  assert fn_payment_settings_save(ta,u,'rzp_live_key2','\x0f'::bytea,null,2,true,true);
  select * into r from fn_payment_settings_get(ta);
  assert r.razorpay_key_secret_enc = '\x0f'::bytea and r.razorpay_webhook_secret_enc = '\x0d0e'::bytea and r.key_version = 2, r::text;
  perform set_config('app.tenant_id', tb::text, true);
  assert not exists (select 1 from fn_payment_settings_get(tb)), 'each institute has its own keys';
  assert not exists (select 1 from fn_payment_settings_get(ta)), 'and cannot read another institute''s';
  perform set_config('app.tenant_id', ta::text, true);

  -- webhook events: handled once
  assert fn_razorpay_events_claim(ta,'evt_1','payment.captured');
  assert not fn_razorpay_events_claim(ta,'evt_1','payment.captured'), 'a second delivery while it is being handled';
  perform fn_razorpay_events_finish(ta,'evt_1','handled');
  assert not fn_razorpay_events_claim(ta,'evt_1','payment.captured'), 'and after it was handled';
  assert (select outcome from razorpay_events where tenant_id = ta and event_id = 'evt_1') = 'handled';
  -- handling failed: released, so Razorpay's retry is handled
  assert fn_razorpay_events_claim(ta,'evt_2','payment.failed');
  perform fn_razorpay_events_release(ta,'evt_2');
  assert (select outcome from razorpay_events where event_id = 'evt_2') = 'retry';
  assert fn_razorpay_events_claim(ta,'evt_2','payment.failed'), 'the retry is taken';
  assert not fn_razorpay_events_claim(ta,'evt_2','payment.failed');
  perform fn_razorpay_events_release(ta,'evt_1');
  assert (select outcome from razorpay_events where event_id = 'evt_1') = 'handled', 'a handled event cannot be released';
  perform set_config('app.tenant_id', tb::text, true);
  assert fn_razorpay_events_claim(tb,'evt_1','payment.captured'), 'event ids are per institute';
  perform set_config('app.tenant_id', ta::text, true);

  -- student sheet: all or nothing
  insert into import_jobs (id, tenant_id, kind, file_name, sheet_name, size_bytes, status, started_at, created_by)
  values (j1, ta, 'students', 'kids.xlsx', 'Sheet1', 100, 'processing', now(), u);
  n := fn_import_students_commit(ta,u,j1, jsonb_build_array(
         jsonb_build_object('id', i1, 'email', 'imp1@kota.in', 'email_key', 'imp1@kota.in', 'name', 'Imp One', 'phone', '9400000001', 'city', 'Kota', 'batch_id', ba),
         jsonb_build_object('id', i2, 'email', 'imp2@kota.in', 'email_key', 'imp2@kota.in', 'name', 'Imp Two', 'phone', '', 'city', '', 'batch_id', null)));
  assert n = 2, n::text;
  assert (select status || '/' || imported_rows from import_jobs where id = j1) = 'completed/2';
  assert fn_student_batch_name(ta,i1) = 'JEE 2027 Morning' and fn_student_batch_name(ta,i2) is null;
  assert (select city from student_profiles where user_id = i1) = 'Kota' and (select city from student_profiles where user_id = i2) is null;
  assert exists (select 1 from series_subscriptions where student_id = i1 and source = 'batch'), 'a batch brings its series';

  insert into import_jobs (id, tenant_id, kind, file_name, sheet_name, size_bytes, status, started_at, created_by)
  values (j2, ta, 'students', 'kids2.xlsx', 'Sheet1', 100, 'processing', now(), u);
  n := fn_import_students_commit(ta,u,j2, jsonb_build_array(
         jsonb_build_object('id', i3, 'email', 'imp3@kota.in', 'email_key', 'imp3@kota.in', 'name', 'Imp Three', 'phone', '', 'city', '', 'batch_id', null),
         jsonb_build_object('id', i4, 'email', 'IMP1@kota.in', 'email_key', 'imp1@kota.in', 'name', 'Imp Again', 'phone', '', 'city', '', 'batch_id', null)));
  assert n = -2, 'one Gmail is taken: ' || n;
  assert not exists (select 1 from users where id in (i3, i4)) and (select status from import_jobs where id = j2) = 'processing', 'nothing was saved';
  n := fn_import_students_commit(ta,u,j2, jsonb_build_array(
         jsonb_build_object('id', i3, 'email', 'imp3@kota.in', 'email_key', 'imp3@kota.in', 'name', 'Imp Three', 'phone', '', 'city', '', 'batch_id', bf),
         jsonb_build_object('id', i4, 'email', 'imp4@kota.in', 'email_key', 'imp4@kota.in', 'name', 'Imp Four', 'phone', '', 'city', '', 'batch_id', bf)));
  assert n = -1, 'the tiny batch has no room: ' || n;
  assert not exists (select 1 from users where id in (i3, i4)) and (select status from import_jobs where id = j2) = 'processing';

  -- lead sheet: all or nothing, a created line on each timeline
  insert into import_jobs (id, tenant_id, kind, file_name, sheet_name, size_bytes, status, started_at, created_by)
  values (j3, ta, 'leads', 'leads.xlsx', 'Sheet1', 100, 'processing', now(), u);
  n := fn_import_leads_commit(ta,u,'Admin A',j3, jsonb_build_array(
         jsonb_build_object('id', i1, 'name', 'Imported Lead', 'phone', '9500000001', 'email', 'lead1@gmail.com', 'email_key', 'lead1@gmail.com', 'city', 'Ajmer', 'parent_name', '', 'exam_code', 'jee-main',
                            'target_year', 2028, 'level', 'class-11', 'source', 'referral', 'referred_by', 'Mr Rao', 'preferred_batch', '', 'counsellor_id', e1, 'course_fee', 100000,
                            'admission_payment', 20000, 'instalment_count', 4, 'whatsapp_opt_in', true),
         jsonb_build_object('id', i2, 'name', 'Imported Two', 'phone', '9500000002', 'email', '', 'email_key', '', 'city', null, 'parent_name', '', 'exam_code', 'neet-ug',
                            'target_year', 2027, 'level', 'dropper', 'source', 'website', 'referred_by', '', 'preferred_batch', '', 'counsellor_id', e1, 'course_fee', 90000,
                            'admission_payment', 90000, 'instalment_count', 1, 'whatsapp_opt_in', null)));
  assert n = 2, n::text;
  assert (select status || '/' || imported_rows from import_jobs where id = j3) = 'completed/2';
  select * into r from fn_leads_get(ta,i1);
  assert r.name = 'Imported Lead' and r.stage = 'new' and r.referred_by = 'Mr Rao' and r.whatsapp_opt_in and r.counsellor_id = e1 and r.course_fee = 100000, r::text;
  assert (select email is null and city = '' and not whatsapp_opt_in from fn_leads_get(ta,i2)), 'blank cells are empty, a missing opt-in is no';
  select * into r from fn_leads_events(ta,i1);
  assert r.code = 'created' and r.params::jsonb = '{"source":"referral","referredBy":"Mr Rao"}'::jsonb and r.by_name = 'Admin A', r::text;
  assert (select count(*) from fn_leads_find_by_phones(ta,array['9500000001','9500000002','9500000099'])) = 2;
  assert (select name from fn_leads_find_by_phones(ta,array['9500000001'])) = 'Imported Lead';
  assert (select count(*) from fn_leads_find_by_phones(ta,null)) = 0;

  insert into import_jobs (id, tenant_id, kind, file_name, sheet_name, size_bytes, status, started_at, created_by)
  values (j4, ta, 'leads', 'leads2.xlsx', 'Sheet1', 100, 'processing', now(), u);
  n := fn_import_leads_commit(ta,u,'Admin A',j4, jsonb_build_array(
         jsonb_build_object('id', i3, 'name', 'New Phone', 'phone', '9500000003', 'email', '', 'email_key', '', 'city', '', 'parent_name', '', 'exam_code', 'jee-main', 'target_year', 2028, 'level', 'class-11',
                            'source', 'website', 'referred_by', '', 'preferred_batch', '', 'counsellor_id', e1, 'course_fee', 1000, 'admission_payment', 1000, 'instalment_count', 1, 'whatsapp_opt_in', false),
         jsonb_build_object('id', i4, 'name', 'Old Phone', 'phone', '9500000001', 'email', '', 'email_key', '', 'city', '', 'parent_name', '', 'exam_code', 'jee-main', 'target_year', 2028, 'level', 'class-11',
                            'source', 'website', 'referred_by', '', 'preferred_batch', '', 'counsellor_id', e1, 'course_fee', 1000, 'admission_payment', 1000, 'instalment_count', 1, 'whatsapp_opt_in', false)));
  assert n = -2, 'a phone that is already a lead: ' || n;
  assert not exists (select 1 from leads where id in (i3, i4)) and (select status from import_jobs where id = j4) = 'processing';
end $$;

\echo '=== 8.16 an institute sees none of another institute''s CRM data'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  n integer; t text;
begin
  perform set_config('app.tenant_id', tb::text, true);
  foreach t in array array['batches','batch_students','leads','lead_events','follow_ups','lead_phone_reveals','fee_plans','fee_instalments','payments','payment_allocations','receipts','receipt_counters','razorpay_events'] loop
    execute format('select count(*) from %I where tenant_id = %L', t, ta) into n;
    assert n = 0, t || ' leaks across institutes: ' || n;
  end loop;
  -- no tenant at all: nothing is readable
  perform set_config('app.tenant_id', '', true);
  foreach t in array array['batches','leads','fee_plans','payments','receipts','razorpay_events'] loop
    execute format('select count(*) from %I', t) into n;
    assert n = 0, t || ' readable without a tenant: ' || n;
  end loop;
  perform set_config('app.tenant_id', ta::text, true);
  select count(*) into n from receipts;
  assert n > 10, 'and the institute itself sees its own: ' || n;
  -- the institute cannot write into another's tables
  begin
    perform set_config('app.tenant_id', tb::text, true);
    insert into leads (id, tenant_id, name, phone, exam_id, target_year, level, source, counsellor_id, course_fee, admission_payment, instalment_count)
    select gen_random_uuid(), ta, 'Smuggled', '9300000999', e.id, 2028, 'class-11', 'website', '00000000-0000-7000-8000-0000000000b1', 1, 1, 1 from exams e limit 1;
    raise exception 'a lead for another institute was accepted';
  exception when insufficient_privilege then
    null;
  end;
  update tenants set gst_registered = false, gstin = null where id = ta;
end $$;

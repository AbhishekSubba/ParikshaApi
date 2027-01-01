\set ON_ERROR_STOP on
\pset pager off
-- Yearly exam plans: free tests per exam, saving a plan, giving and taking it back, what it opens, and the add-only log.
-- Runs as the application role, after the other files. It uses an exam of its own (rrb-ntpc), so their data does not matter.

\echo '=== 15.1 plans: save, list, unknown items, duplicate names'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000001501';
  p1 uuid := '00000000-0000-7000-8000-000000001511'; p2 uuid := '00000000-0000-7000-8000-000000001512';
  r record;
begin
  assert (select count(*) from fn_exam_plans_exams()) = 9;
  assert (select free_test_count from fn_exam_plans_exams() where code = 'rrb-ntpc') = 5;
  perform fn_series_create(u,s1,'rrb-ntpc','rrb-plan-series','Railway plan series','','',null,500,500,12,0);
  assert fn_series_update(u,s1,'Railway plan series','','published',null,null);

  assert fn_exam_plans_save(u,p1,true,'Railway year','',50,true,'[{"examCode":"rrb-ntpc","seriesId":null,"freeTests":null}]') = 'ok';
  assert fn_exam_plans_save(u,p2,true,'railway YEAR','',50,true,'[{"examCode":"rrb-ntpc"}]') = 'duplicate_name';
  assert fn_exam_plans_save(u,p2,true,'Other','',50,true,'[{"examCode":"gate"}]') = 'unknown_item';
  assert fn_exam_plans_save(u,p2,true,'Other','',50,true,jsonb_build_array(jsonb_build_object('seriesId', gen_random_uuid()))) = 'unknown_item';
  assert fn_exam_plans_save(u,gen_random_uuid(),false,'Nothing','',50,true,'[{"examCode":"rrb-ntpc"}]') = 'not_found';
  assert fn_exam_plans_save(u,p2,true,'SSC combo','both',80,false,'[{"examCode":"ssc-cgl","freeTests":2},{"examCode":"ssc-chsl","freeTests":3}]') = 'ok';

  -- a plan nobody holds may change what it holds
  assert fn_exam_plans_save(u,p2,false,'SSC combo','both',90,false,'[{"examCode":"ssc-cgl","freeTests":2},{"examCode":"bank-po","freeTests":3}]') = 'ok';
  select * into r from fn_exam_plans_list(false) where id = p2;
  assert r.price = 90 and r.times_given = 0 and r.items::jsonb -> 1 ->> 'examCode' = 'bank-po' and (r.items::jsonb -> 1 ->> 'freeTests')::int = 3, r::text;
  assert (select count(*) from fn_exam_plans_list(true) where id = p2) = 0, 'off sale is not public';
end $$;

\echo '=== 15.2 a plan opens the series of its exam, also tests added later, until its end date'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000001501';
  p1 uuid := '00000000-0000-7000-8000-000000001511';
  st uuid := '00000000-0000-7000-8000-000000001521';
  t1 uuid := '00000000-0000-7000-8000-000000001531'; t2 uuid := '00000000-0000-7000-8000-000000001532';
  g record; g2 record; r record;
begin
  perform fn_students_create(st, 'plan@kota.in', 'plan@kota.in', 'Planner', null, 'Kota');
  assert fn_exam_plans_set_free_tests(u,'rrb-ntpc',1);
  assert not fn_exam_plans_set_free_tests(u,'gate',1);
  perform fn_tests_save(u,t1,true,s1,'rrb-ntpc','Railway 01','full',90,0,0,'scheduled',now()+interval '1 day',null,false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null,'approved');

  assert (select is_free from fn_tests_access_context(t1,st)), 'the first test of the exam is free';
  assert not exists (select 1 from fn_student_plans_give(u,st,gen_random_uuid(),50,now()));
  assert not exists (select 1 from fn_student_plans_give(u,u,p1,50,now())), 'only a student';

  select * into g from fn_student_plans_give(u,st,p1,50,now());
  assert not g.extended and g.valid_until > now() + interval '360 days', g::text;

  -- added after the student got the plan
  perform fn_tests_save(u,t2,true,s1,'rrb-ntpc','Railway 02','full',90,0,0,'scheduled',now()+interval '2 days',null,false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null,'approved');
  assert not (select is_free from fn_tests_access_context(t2,st));
  assert (select subscription_valid_until from fn_tests_access_context(t2,st)) = g.valid_until;
  assert fn_student_plan_until(st,s1,g.valid_until) is null, 'locked again after the year';
  assert (select count(*) from fn_me_series_subscriptions(st,now()) where series_id = s1) = 1;
  assert (select count(*) from fn_me_tests(st,s1,now())) = 2;

  -- a series that is not released stays shut, whatever plan the student holds
  assert fn_series_update(u,s1,'Railway plan series','','draft',null,null);
  assert (select subscription_valid_until from fn_tests_access_context(t2,st)) is null, 'draft series opened';
  assert (select count(*) from fn_me_tests(st,s1,now())) = 0;
  assert (select count(*) from fn_me_series_subscriptions(st,now()) where series_id = s1) = 0;
  assert fn_series_update(u,s1,'Railway plan series','','published',null,null);

  -- a second time starts when the first ends, and each keeps its own price
  select * into g2 from fn_student_plans_give(u,st,p1,60,now());
  assert g2.extended and g2.valid_from = g.valid_until, g2::text;
  assert (select array_agg(price_paid order by valid_from) from fn_student_plans_list(p1)) = array[50.00,60.00]::numeric[];

  -- a sold plan keeps what it holds; its price may change, and what was paid stays
  assert fn_exam_plans_save(u,p1,false,'Railway year','',70,true,'[{"examCode":"rrb-ntpc"},{"examCode":"ssc-cgl"}]') = 'locked';
  assert fn_exam_plans_save(u,p1,false,'Railway year','',70,true,'[{"examCode":"rrb-ntpc"}]') = 'ok';
  assert (select times_given from fn_exam_plans_list(true) where id = p1) = 2;
  assert (select min(price_paid) from fn_student_plans_list(p1)) = 50;

  assert fn_student_plans_revoke(u,g.id);
  assert fn_student_plans_revoke(u,g2.id);
  assert not fn_student_plans_revoke(u,g.id), 'already taken back';
  assert (select subscription_valid_until from fn_tests_access_context(t2,st)) is null;
  assert (select count(*) from fn_me_series_subscriptions(st,now()) where series_id = s1) = 0;

  select * into r from fn_exam_plan_changes_list(1);
  assert r.action = 'plan-taken-away' and r.student_name = 'Planner', r::text;
  assert exists (select 1 from fn_exam_plan_changes_list(100) where action = 'free-tests-changed' and old_value = '5' and new_value = '1');
end $$;

\echo '=== 15.2b a plan bought online, with a coupon, and refunded'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000001501';
  p1 uuid := '00000000-0000-7000-8000-000000001511'; p2 uuid := '00000000-0000-7000-8000-000000001512';
  st uuid := '00000000-0000-7000-8000-000000001521';
  c1 uuid := gen_random_uuid(); pay1 uuid := gen_random_uuid(); pay2 uuid := gen_random_uuid(); pay3 uuid := gen_random_uuid();
  failed boolean := false;
  r record; r2 record;
begin
  perform fn_coupons_create(u,c1,null,'PLANTEST','percent',10,null,null,p1);
  begin perform fn_coupons_create(u,gen_random_uuid(),s1,'PLANBOTH','percent',10,null,null,p1); exception when check_violation then failed := true; end;
  assert failed, 'a coupon for a series and a plan at once';
  assert (select exam_plan_id = p1 and series_id is null from fn_coupons_find('plantest'));
  assert (select count(*) from fn_coupons_list('{}', array[p1])) = 1;
  assert (select count(*) from fn_coupons_list(array[s1])) = 0, 'not in the list of a series';

  assert fn_payments_create(pay1,st,'plan',null,null,90,0,90,'order_pl0',p2) = 'exam_plan_not_found', 'off sale';
  assert fn_payments_create(pay1,st,'plan',null,c1,70,7,63,'order_pl1',p1) = 'ok';
  assert fn_student_plan_until(st,s1,now()) is null, 'nothing before the money';

  select * into r from fn_payments_mark_paid(pay1,'pay_pl1','UPI',now());
  assert r.code = 'ok' and r.newly_paid and r.receipt_number is not null, r::text;
  select * into r2 from fn_payments_mark_paid(pay1,'pay_pl1','UPI',now());
  assert r2.code = 'ok' and not r2.newly_paid and r2.receipt_id = r.receipt_id, r2::text;
  assert (select count(*) from student_plans where payment_id = pay1 and source = 'purchase' and price_paid = 63) = 1;
  assert fn_student_plan_until(st,s1,now()) > now() + interval '360 days';
  assert (select used_count from fn_coupons_find('PLANTEST')) = 1;
  assert (select description from receipts where payment_id = pay1) = 'Yearly plan: Railway year';
  assert (select title = 'Railway year' and exam_plan_id = p1 from fn_payments_mine(st) where id = pay1);

  -- bought again: it starts when the first one ends
  assert fn_payments_create(pay2,st,'plan',null,null,70,0,70,'order_pl2',p1) = 'ok';
  perform fn_payments_mark_paid(pay2,'pay_pl2','UPI',now());
  assert (select b.valid_from = a.valid_until from student_plans a, student_plans b where a.payment_id = pay1 and b.payment_id = pay2);

  assert (select code from fn_payments_refund(pay2,u,'test',null)) = 'ok';
  assert (select code from fn_payments_refund(pay1,u,'test',null)) = 'ok';
  assert (select count(*) from student_plans where payment_id in (pay1, pay2) and status = 'revoked') = 2;
  assert fn_student_plan_until(st,s1,now()) is null, 'a refund closes the plan';
  assert (select used_count from fn_coupons_find('PLANTEST')) = 0;

  -- what a plan holds stays still while a student is paying for it
  assert fn_exam_plans_save(u,p2,false,'SSC combo','both',90,true,'[{"examCode":"ssc-cgl","freeTests":2},{"examCode":"bank-po","freeTests":3}]') = 'ok';
  assert fn_payments_create(pay3,st,'plan',null,null,90,0,90,'order_pl3',p2) = 'ok';
  assert fn_exam_plans_save(u,p2,false,'SSC combo','both',90,true,'[{"examCode":"ssc-cgl"}]') = 'locked';
end $$;

\echo '=== 15.3 the application cannot rewrite what was bought or the log'
do $$
declare failed integer := 0;
begin
  begin update exam_plan_changes set subject = 'x'; exception when insufficient_privilege then failed := failed + 1; end;
  begin delete from exam_plan_changes; exception when insufficient_privilege then failed := failed + 1; end;
  begin update student_plans set price_paid = 0; exception when insufficient_privilege then failed := failed + 1; end;
  begin delete from student_plans; exception when insufficient_privilege then failed := failed + 1; end;
  begin delete from exam_plans; exception when insufficient_privilege then failed := failed + 1; end;
  begin update exams set name = 'x'; exception when insufficient_privilege then failed := failed + 1; end;
  assert failed = 6, 'allowed: ' || (6 - failed);
end $$;
\echo 'EXAM PLANS OK'

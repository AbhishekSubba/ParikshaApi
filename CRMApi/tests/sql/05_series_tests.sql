\set ON_ERROR_STOP on
\pset pager off
-- Module 3: series, coupons, tests, sections, marking rules, status over time, access.
-- Runs as the application role, after 01_content.sql has created the two institutes and their questions.

\echo '=== 5.1 series: create, unique slug, list shape, update, pricing'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000501'; s2 uuid := '00000000-0000-7000-8000-000000000502';
  r record; failed boolean;
begin
  select * into r from fn_series_create(u,s1,'jee-main','jee-main-2027','JEE Main 2027','Practice like the real thing','',array['25 full tests','Rank and percentile'],2999,4999,12,2);
  assert r.slug = 'jee-main-2027', r.slug;
  select * into r from fn_series_create(u,s2,'jee-main','jee-main-2027','JEE Main 2027 again','', null, null,1999,1999,6,0);
  assert r.slug = 'jee-main-2027-2', 'second slug ' || r.slug;

  select * into r from fn_series_list(s1,null,false);
  assert r.name = 'JEE Main 2027' and r.exam_code = 'jee-main' and r.status = 'draft', r::text;
  assert r.test_count = 0 and r.enrolled = 0 and r.starts_at is null and r.next_test_at is null and cardinality(r.languages) = 0, r::text;
  assert r.price = 2999 and r.mrp = 4999 and r.free_test_count = 0 and r.features[1] = '25 full tests', r::text;
  assert (select count(*) from fn_series_list(null,null,false)) = 2;
  assert (select count(*) from fn_series_list(null,null,true)) = 0, 'drafts are not public';
  assert (select count(*) from fn_series_list(null,'jee-main-2027-2',false)) = 1;

  assert fn_series_update(u,s1,'JEE Main 2027 Test Series','Sharper tagline','published',null,null);
  select * into r from fn_series_list(s1,null,true);
  assert r.name = 'JEE Main 2027 Test Series' and r.status = 'published' and r.features[2] = 'Rank and percentile', 'optional fields kept: ' || r::text;
  assert not fn_series_update(u,gen_random_uuid(),'x y z','','draft',null,null), 'unknown series';

  assert fn_series_update_pricing(u,s1,2499,4999,18);
  select * into r from fn_series_list(s1,null,false);
  assert r.price = 2499 and r.validity_months = 18, r::text;

  failed := false;
  begin perform fn_series_update_pricing(u,s1,5000,4999,12); exception when check_violation then failed := true; end;
  assert failed, 'price above mrp was accepted';

  failed := false;
  begin perform fn_series_create(u,gen_random_uuid(),'no-such-exam','x','Some name','',null,null,1,1,1,0); exception when sqlstate 'PK021' then failed := true; end;
  assert failed, 'unknown exam was accepted';

  assert (select count(*) from fn_series_options()) = 2;
  assert (select count(*) from fn_series_summary() where series_count = 2 and enrolments = 0 and earned_this_year = 0) = 1;
end $$;

\echo '=== 5.2 coupons'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000501'; c1 uuid := '00000000-0000-7000-8000-000000000511';
  r record; failed boolean;
begin
  perform fn_coupons_create(u,c1,s1,'  early10 ','percent',10,now()+interval '10 days',100);
  select * into r from fn_coupons_find('EARLY10');
  assert r.code = 'EARLY10' and r.series_id = s1 and r.kind = 'percent' and r.value = 10 and r.used_count = 0 and r.active, r::text;
  assert (select count(*) from fn_coupons_find('early10')) = 1, 'find is case blind';
  assert (select count(*) from fn_coupons_list(array[s1])) = 1;

  failed := false;
  begin perform fn_coupons_create(u,gen_random_uuid(),s1,'EARLY10','amount',100,null,null); exception when unique_violation then failed := true; end;
  assert failed, 'duplicate code was accepted';
  failed := false;
  begin perform fn_coupons_create(u,gen_random_uuid(),s1,'BIG95','percent',95,null,null); exception when check_violation then failed := true; end;
  assert failed, 'percent above 90 was accepted';
end $$;

\echo '=== 5.3 tests: save a draft with sections, rules and questions'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000501';
  t1 uuid := '00000000-0000-7000-8000-000000000601';
  sec1 uuid := '00000000-0000-7000-8000-000000000611'; sec2 uuid := '00000000-0000-7000-8000-000000000612';
  q1 uuid := gen_random_uuid(); q2 uuid := gen_random_uuid(); q3 uuid := gen_random_uuid();
  jsid uuid; jtid uuid; msid uuid; mtid uuid; r record; n int; sections jsonb;
begin
  select subject_id, topic_id into jsid, jtid from fn_taxonomy_resolve('jee','Physics','Gravitation');
  select subject_id, topic_id into msid, mtid from fn_taxonomy_resolve('jee','Mathematics','Quadratic Equations');
  perform fn_question_create(q1,u,'jee',jsid,jtid,'numerical','easy','<p>P1</p>','P1',md5('P1'),'',4,0,5,0,null,null,null,'published','[]',null,null,null,null,null);
  perform fn_question_create(q2,u,'jee',jsid,jtid,'numerical','easy','<p>P2</p>','P2',md5('P2'),'',4,0,6,0,null,null,null,'published','[]',null,null,null,null,null);
  perform fn_question_create(q3,u,'jee',msid,mtid,'numerical','easy','<p>M1</p>','M1',md5('M1'),'',4,0,7,0,null,null,null,'published','[]',null,null,null,null,null);

  -- the question info routine reports subject and status, and drops ids that are not ours
  select count(*) into n from fn_tests_question_info(array[q1,q2,q3,gen_random_uuid()]);
  assert n = 3, 'info rows ' || n;
  assert (select subject_name from fn_tests_question_info(array[q3])) = 'Mathematics';

  sections := jsonb_build_array(
    jsonb_build_object('id', sec1, 'name', 'Physics', 'subject_name', 'Physics', 'display_order', 1, 'question_count', 2,
      'duration_minutes', null, 'max_attempt_questions', null,
      'rules', jsonb_build_array(jsonb_build_object('question_type','numerical','marks_correct',4,'marks_negative',0,'unattempted_marks',0,'partial_marking',false,'partial_marks_per_option',null)),
      'question_ids', jsonb_build_array(q2, q1)),
    jsonb_build_object('id', sec2, 'name', 'Mathematics', 'subject_name', 'Mathematics', 'display_order', 2, 'question_count', 2,
      'rules', jsonb_build_array(jsonb_build_object('question_type','single','marks_correct',4,'marks_negative',1)),
      'question_ids', jsonb_build_array(q3)));

  assert fn_tests_save(u,t1,true,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'series',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,null);

  select * into r from fn_tests_get(t1);
  assert r.name = 'JEE Main 2027 · Full Test 01' and r.status = 'draft' and r.stored_status = 'draft' and r.family = 'jee', r::text;
  assert r.question_count = 4 and r.total_marks = 16 and r.languages = array['en','hi'] and r.series_name = 'JEE Main 2027 Test Series', r::text;
  assert r.shuffle_questions and r.warn_on_tab_switch and r.tab_switch_limit = 3 and not r.allow_pause and r.registered = 0, r::text;

  assert (select count(*) from fn_tests_sections(t1)) = 2;
  assert (select name from fn_tests_sections(t1) where display_order = 2) = 'Mathematics';
  assert (select count(*) from fn_tests_section_rules(t1)) = 2;
  assert (select marks_negative from fn_tests_section_rules(t1) where question_type = 'single') = 1;

  -- questions come back in section order, then in the order they were sent
  assert (select count(*) from fn_tests_questions(t1)) = 3;
  assert (select stem_preview from fn_tests_questions(t1) where section_id = sec1 and display_order = 1) = 'P2';
  assert (select stem_preview from fn_tests_questions(t1) where section_id = sec1 and display_order = 2) = 'P1';
  assert (select used_in_tests from fn_tests_questions(t1) where id = q1) = 1, 'used in tests';
  assert (select used_in_tests from fn_question_usage(q1)) = 1;

  -- batches: saved with the test, read back, replaced on the next save
  declare b1 uuid := '00000000-0000-7000-8000-0000000000d1'; b2 uuid := '00000000-0000-7000-8000-0000000000d2';
  begin
    assert fn_batches_create(b1,u,'Test batch one','jee','','',30,0,current_date,null) = 'ok';
    assert fn_batches_create(b2,u,'Test batch two','jee','','',30,0,current_date,null) = 'ok';
    perform fn_tests_save(u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'batches',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,array[b1,b2,b1]);
    assert (select count(*) from fn_tests_batch_ids(t1)) = 2, 'batch ids are distinct';
    perform fn_tests_save(u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'series',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,null);
    assert (select count(*) from fn_tests_batch_ids(t1)) = 0, 'a save with no batches clears them';

    -- only batches that exist: not an unknown one, not a deleted one
    declare
      b4 uuid := '00000000-0000-7000-8000-0000000000d4';
      bad uuid; refused integer := 0;
    begin
      assert fn_batches_create(b4,u,'Test batch gone','jee','','',30,0,current_date,null) = 'ok';
      perform fn_tests_save(u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'batches',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,array[b1,b4]);
      update batches set deleted_at = now() where id = b4;
      perform fn_tests_save(u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'batches',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,array[b1,b4]);
      assert (select count(*) from fn_tests_batch_ids(t1)) = 2, 'a batch deleted later does not stop the test from being saved';
      perform fn_tests_save(u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'batches',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,array[b1]);
      foreach bad in array array[b4, gen_random_uuid()] loop
        begin
          perform fn_tests_save(u,t1,false,s1,'jee-main','Must not be saved','full',180,4,16,'draft',null,null,false,'batches',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,array[b1,bad]);
        exception when sqlstate 'PK022' then refused := refused + 1; end;
      end loop;
      assert refused = 2, 'batches refused: ' || refused;
      assert (select name from fn_tests_get(t1)) <> 'Must not be saved', 'nothing of a refused save stays';
      assert (select array_agg(batch_id) from fn_tests_batch_ids(t1)) = array[b1];
      perform fn_tests_save(u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'series',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,null);
    end;
  end;

  -- unknown test on update is reported, not raised
  assert not fn_tests_save(u,gen_random_uuid(),false,s1,'jee-main','Nobody home','full',180,1,4,'draft',null,null,false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null);
end $$;

\echo '=== 5.4 tests: update replaces sections, add questions, list and filters'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000501';
  t1 uuid := '00000000-0000-7000-8000-000000000601'; t2 uuid := '00000000-0000-7000-8000-000000000602';
  sec1 uuid := '00000000-0000-7000-8000-000000000611'; sec2 uuid := '00000000-0000-7000-8000-000000000612';
  q4 uuid := gen_random_uuid(); msid uuid; mtid uuid; r record; n int;
  opens timestamptz := now() + interval '3 days';
begin
  select subject_id, topic_id into msid, mtid from fn_taxonomy_resolve('jee','Mathematics','Quadratic Equations');
  perform fn_question_create(q4,u,'jee',msid,mtid,'numerical','easy','<p>M2</p>','M2',md5('M2'),'',4,0,8,0,null,null,null,'published','[]',null,null,null,null,null);

  assert fn_tests_add_questions(u,t1,array[sec2],array[q4],'draft');
  assert (select count(*) from fn_tests_questions(t1)) = 4;
  assert (select display_order from fn_tests_questions(t1) where id = q4) = 2, 'appended after the first maths question';
  -- the same question twice is ignored, not doubled
  assert fn_tests_add_questions(u,t1,array[sec2],array[q4],'draft');
  assert (select count(*) from fn_tests_questions(t1)) = 4;
  assert not fn_tests_add_questions(u,gen_random_uuid(),array[sec2],array[q4],'draft');

  -- schedule: update with a date three days ahead
  assert fn_tests_save(u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'scheduled',opens,opens + interval '180 minutes',false,'series',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',
    (select jsonb_agg(jsonb_build_object('id', s.id, 'name', s.name, 'subject_name', s.subject_name, 'display_order', s.display_order, 'question_count', s.question_count,
       'rules', '[]'::jsonb,
       'question_ids', (select coalesce(jsonb_agg(q.id order by q.display_order), '[]'::jsonb) from fn_tests_questions(t1) q where q.section_id = s.id)) order by s.display_order)
     from fn_tests_sections(t1) s), null, 'approved');
  select * into r from fn_tests_get(t1);
  assert r.status = 'scheduled' and r.opens_at = opens, r::text;
  assert (select count(*) from fn_tests_questions(t1)) = 4, 'questions survived the replace';
  assert (select count(*) from fn_tests_section_rules(t1)) = 0, 'rules were replaced by what was sent';

  -- a second, draft test with no date, in no series
  assert fn_tests_save(u,t2,true,null,'neet-ug','NEET practice','chapter',60,0,0,'draft',null,null,false,'free',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null);

  select count(*) into n from fn_tests_list(null,null,null,0,10);
  assert n = 2, 'list ' || n;
  assert (select id from fn_tests_list(null,null,null,0,10) limit 1) = t1, 'dated test first, undated draft last';
  assert (select total_count from fn_tests_list(null,null,null,0,1)) = 2, 'total is not the page size';
  assert (select count(*) from fn_tests_list(null,null,null,5,10)) = 0, 'past the end is empty';
  assert (select count(*) from fn_tests_list('draft',null,null,0,10)) = 1;
  assert (select count(*) from fn_tests_list('scheduled',null,null,0,10)) = 1;
  assert (select count(*) from fn_tests_list('ended',null,null,0,10)) = 0;
  assert (select count(*) from fn_tests_list(null,s1,null,0,10)) = 1;
  assert (select count(*) from fn_tests_list(null,null,'FULL test',0,10)) = 1, 'search is case blind';
  assert (select count(*) from fn_tests_list(null,null,'100%',0,10)) = 0, 'search is not a pattern';
  select * into r from fn_tests_list(null,null,'full',0,10);
  assert r.total_questions = 4 and r.added_questions = 4 and r.series_name = 'JEE Main 2027 Test Series' and r.exam_code = 'jee-main', r::text;
end $$;

\echo '=== 5.5 series list reflects its tests'
do $$
declare
  s1 uuid := '00000000-0000-7000-8000-000000000501'; r record;
begin
  select * into r from fn_series_list(s1,null,false);
  assert r.test_count = 1 and r.full_count = 1 and r.chapter_count = 0, r::text;
  assert r.languages = array['en','hi'], r::text;
  assert r.starts_at is not null and r.next_test_at is null, 'not started: starts_at is set, next_test_at is not';
  assert (select count(*) from fn_series_tests(s1)) = 1;
  assert (select question_count from fn_series_tests(s1)) = 4;
end $$;

\echo '=== 5.6 status follows the clock: live, then closed, and the job saves it'
do $$
declare
  s1 uuid := '00000000-0000-7000-8000-000000000501';
  t1 uuid := '00000000-0000-7000-8000-000000000601'; r record; n int;
begin
  -- time passes: the window opened an hour ago
  update tests set opens_at = now() - interval '1 hour', closes_at = now() + interval '2 hours' where id = t1;
  assert (select status from fn_tests_get(t1)) = 'live', 'effective status is live';
  assert (select stored_status from fn_tests_get(t1)) = 'scheduled', 'nothing saved yet';
  assert (select count(*) from fn_tests_list('live',null,null,0,10)) = 1;
  assert (select id from fn_tests_list(null,null,null,0,10) limit 1) = t1, 'live first';

  perform set_config('app.platform','on',true);
  select count(*) into n from fn_tests_sync_status();
  assert n = 1, 'one test went live, got ' || n;
  assert (select stored_status from fn_tests_get(t1)) = 'live';
  select count(*) into n from fn_tests_sync_status();
  assert n = 0, 'second run changes nothing, got ' || n;

  select * into r from fn_series_list(s1,null,false);
  assert r.starts_at is null, 'started: no starts_at';

  update tests set opens_at = now() - interval '5 hours', closes_at = now() - interval '2 hours' where id = t1;
  assert (select status from fn_tests_get(t1)) = 'closed';
  assert (select count(*) from fn_tests_list('ended',null,null,0,10)) = 1;
  select * into r from fn_tests_sync_status();
  assert r.new_status = 'closed' and r.test_id = t1, r::text;
  assert (select stored_status from fn_tests_get(t1)) = 'closed';
end $$;

\echo '=== 5.7 an open test is frozen: the routines and the triggers refuse changes'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000501'; t1 uuid := '00000000-0000-7000-8000-000000000601';
  sec1 uuid := '00000000-0000-7000-8000-000000000611'; q uuid; failed boolean;
begin
  select id into q from fn_tests_questions(t1) limit 1;

  failed := false;
  begin perform fn_tests_save(u,t1,false,s1,'jee-main','Renamed','full',180,4,16,'draft',null,null,false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null);
  exception when sqlstate 'PK020' then failed := true; end;
  assert failed, 'save on a closed test was accepted';

  failed := false;
  begin perform fn_tests_add_questions(u,t1,array[sec1],array[gen_random_uuid()],'draft');
  exception when sqlstate 'PK020' then failed := true; end;
  assert failed, 'add questions to a closed test was accepted';

  failed := false;
  begin delete from test_questions where test_id = t1; exception when sqlstate 'PK020' then failed := true; end;
  assert failed, 'trigger let a question be removed';

  failed := false;
  begin update test_sections set question_count = 3 where test_id = t1; exception when sqlstate 'PK020' then failed := true; end;
  assert failed, 'trigger let a section change';

  failed := false;
  begin insert into test_section_rules (section_id, question_type, marks_correct) values (sec1, 'multiple', 4);
  exception when sqlstate 'PK020' then failed := true; end;
  assert failed, 'trigger let a rule be added';
  assert (select count(*) from fn_tests_questions(t1)) = 4, 'nothing was lost';
end $$;

\echo '=== 5.8 access: free tests, subscriptions, extend, revoke, expire'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000501'; s2 uuid := '00000000-0000-7000-8000-000000000502';
  t1 uuid := '00000000-0000-7000-8000-000000000601'; t3 uuid := '00000000-0000-7000-8000-000000000603'; t4 uuid := '00000000-0000-7000-8000-000000000604';
  st uuid := '00000000-0000-7000-8000-000000000701'; r record;
begin
  perform fn_students_create(st, 'kid@kota.in', 'kid@kota.in', 'Kid', null, 'Kota');
  assert (select count(*) from fn_students_find_by_emails(array['kid@kota.in','nobody@kota.in'])) = 1;
  assert (select count(*) from fn_students_find_by_emails(array['t1@kota.in'])) = 0, 'a teacher is not a student';

  -- two more tests in the series, scheduled in the future: t3 opens first, t4 later. The exam has 5 free tests and t1 is the oldest.
  perform fn_tests_save(u,t3,true,s1,'jee-main','Full Test 02','full',180,0,0,'scheduled',now()+interval '2 days',now()+interval '2 days 3 hours',false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null,'approved');
  perform fn_tests_save(u,t4,true,s1,'jee-main','Full Test 03','full',180,0,0,'scheduled',now()+interval '9 days',now()+interval '9 days 3 hours',false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null,'approved');

  -- 5 free tests for the exam and three tests in its only published series: all free
  assert (select is_free from fn_tests_access_context(t1,st));
  assert (select is_free from fn_tests_access_context(t4,st));
  assert fn_exam_plans_set_free_tests(u,'jee-main',1);
  assert (select free_test_count from fn_series_list(s1,null,false)) = 1;
  assert (select array_agg(is_free order by opens_at) from fn_series_tests(s1)) = array[true,false,false];
  assert (select is_free from fn_tests_access_context(t1,st)), 'oldest test is free';
  assert not (select is_free from fn_tests_access_context(t3,st)), 'second test is not free';
  assert (select subscription_valid_until from fn_tests_access_context(t3,st)) is null;
  assert not (select in_batch from fn_tests_access_context(t3,st));
  assert (select status from fn_tests_access_context(t3,st)) = 'scheduled';

  select * into r from fn_subscriptions_grant(u,st,s1,'manual',null,null,0,now(),now()+interval '30 days');
  assert r.id is not null and not r.extended, r::text;
  assert (select subscription_valid_until from fn_tests_access_context(t3,st)) is not null, 'subscription is seen';
  assert (select enrolled from fn_series_list(s1,null,false)) = 1;

  select * into r from fn_subscriptions_grant(u,st,s1,'purchase',null,null,2499,now(),now()+interval '10 days');
  assert r.extended, 'second grant extends';
  assert r.valid_until > now() + interval '29 days', 'end date never moves in: ' || r.valid_until;
  select * into r from fn_subscriptions_grant(u,st,s1,'purchase',null,null,0,now(),now()+interval '60 days');
  assert r.valid_until > now() + interval '59 days', 'end date moved out';
  assert (select count(*) from series_subscriptions where student_id = st and series_id = s1 and status = 'active') = 1, 'one active row';
  assert (select earned_this_year from fn_series_summary()) = 0, 'a manual grant earns nothing';

  -- not a student of this institute, or a series of another institute
  assert not exists (select 1 from fn_subscriptions_grant(u,gen_random_uuid(),s1,'manual',null,null,0,now(),now()+interval '1 day'));
  assert not exists (select 1 from fn_subscriptions_grant(u,u,s1,'manual',null,null,0,now(),now()+interval '1 day')), 'an admin is not a student';
  assert not exists (select 1 from fn_subscriptions_grant(u,st,gen_random_uuid(),'manual',null,null,0,now(),now()+interval '1 day'));

  assert fn_subscriptions_revoke(st,s1);
  assert (select subscription_valid_until from fn_tests_access_context(t3,st)) is null, 'revoked';
  assert not fn_subscriptions_revoke(st,s1), 'nothing left to revoke';

  -- expire: grant again, move the end into the past, run the job
  perform fn_subscriptions_grant(u,st,s1,'purchase',null,null,2499,now() - interval '40 days',now() + interval '1 day');
  update series_subscriptions set valid_until = now() - interval '1 minute' where student_id = st and status = 'active';
  assert (select subscription_valid_until from fn_tests_access_context(t3,st)) is null, 'past the end date';
  perform set_config('app.platform','on',true);
  call sp_subscriptions_expire();
  assert (select count(*) from series_subscriptions where student_id = st and status = 'expired') = 1;
  assert (select earned_this_year from fn_series_summary()) = 2499;
  perform set_config('app.platform','off',true);
end $$;
\echo 'MODULE 3 OK'

-- The cards of the pricing page: what is stored, what a visitor's list leaves out, and what the application may not do.
do $$
declare
  u uuid := (select id from users order by created_at limit 1);
  r record;
begin
  assert (select array_agg(id) from fn_pricing_plans_list(true)) = array['plan-single','plan-all-access','plan-crash'], 'three cards in order';
  assert (select bool_and(hidden_parts = '{}' and hidden_features = '{}') from fn_pricing_plans_list(false)), 'all shown in full at first';

  assert fn_pricing_plans_update(u,'plan-crash','Crash','','Short',999.50,'once',array['A','B'],array['B'],true,'Go',false,array['tag','price']);
  select * into r from fn_pricing_plans_list(false) where id = 'plan-crash';
  assert r.name = 'Crash' and r.price = 999.50 and r.features = array['A','B'] and r.hidden_features = array['B'], 'the text is saved';
  assert r.highlighted and not r.is_visible and r.hidden_parts = array['tag','price'], 'what is hidden is saved';
  assert r.action = 'buy', 'the button still leads to the same place';
  assert (select count(*) from fn_pricing_plans_list(true)) = 2, 'a card that is off is not in the public list';
  assert (select count(*) from fn_pricing_plans_list(false)) = 3, 'the admin still sees it';
  assert not fn_pricing_plans_update(u,'plan-none','X','','',1,'','{}','{}',false,'',true,'{}'), 'unknown card';

  begin
    perform fn_pricing_plans_update(u,'plan-crash','Crash','','',1,'','{}','{}',false,'',true,array['name']);
    assert false, 'an unknown part must be refused';
  exception when check_violation then null; end;
  begin
    perform fn_pricing_plans_update(u,'plan-crash','Crash','','',1,'',array['A'],array['Z'],false,'',true,'{}');
    assert false, 'only a line of the card can be hidden';
  exception when check_violation then null; end;
  begin
    delete from pricing_plans;
    assert false, 'the application cannot delete a card';
  exception when insufficient_privilege then null; end;
end $$;

-- A new card of the pricing page: last in the order, off until it is shown, and no more than the limit.
do $$
declare
  u uuid := (select id from users order by created_at limit 1);
begin
  assert fn_pricing_plans_create(u,'plan-new','New','Tag','Sum',500,'once',array['A','B'],array['B'],false,'Go','browse',false,array['tag'],4), 'added';
  assert (select (array_agg(id))[4] from fn_pricing_plans_list(false)) = 'plan-new', 'the new card is the last one';
  assert (select action = 'browse' and hidden_parts = array['tag'] and hidden_features = array['B'] from fn_pricing_plans_list(false) where id = 'plan-new');
  assert not exists (select 1 from fn_pricing_plans_list(true) where id = 'plan-new'), 'a new card that is off is not public';
  assert not fn_pricing_plans_create(u,'plan-more','More','','',1,'','{}','{}',false,'','buy',true,'{}',4), 'the limit holds';
  assert (select count(*) from fn_pricing_plans_list(false)) = 4, 'nothing was added past the limit';
  begin
    perform fn_pricing_plans_create(u,'plan-bad','Bad','','',1,'','{}','{}',false,'','other',true,'{}',9);
    assert false, 'an unknown action must be refused';
  exception when check_violation then null; end;
end $$;

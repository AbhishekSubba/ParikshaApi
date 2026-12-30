\set ON_ERROR_STOP on
\pset pager off
-- Module 3: series, coupons, tests, sections, marking rules, status over time, access.
-- Runs as the application role, after 01_content.sql has created the two institutes and their questions.

\echo '=== 5.1 series: create, unique slug, list shape, update, pricing'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000501'; s2 uuid := '00000000-0000-7000-8000-000000000502';
  r record; failed boolean;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select * into r from fn_series_create(ta,u,s1,'jee-main','jee-main-2027','JEE Main 2027','Practice like the real thing','',array['25 full tests','Rank and percentile'],2999,4999,12,2);
  assert r.slug = 'jee-main-2027', r.slug;
  select * into r from fn_series_create(ta,u,s2,'jee-main','jee-main-2027','JEE Main 2027 again','', null, null,1999,1999,6,0);
  assert r.slug = 'jee-main-2027-2', 'second slug ' || r.slug;

  select * into r from fn_series_list(ta,s1,null,false);
  assert r.name = 'JEE Main 2027' and r.exam_code = 'jee-main' and r.status = 'draft', r::text;
  assert r.test_count = 0 and r.enrolled = 0 and r.starts_at is null and r.next_test_at is null and cardinality(r.languages) = 0, r::text;
  assert r.price = 2999 and r.mrp = 4999 and r.free_test_count = 2 and r.features[1] = '25 full tests', r::text;
  assert (select count(*) from fn_series_list(ta,null,null,false)) = 2;
  assert (select count(*) from fn_series_list(ta,null,null,true)) = 0, 'drafts are not public';
  assert (select count(*) from fn_series_list(ta,null,'jee-main-2027-2',false)) = 1;
  assert (select count(*) from fn_series_list(tb,null,null,false)) = 0, 'other institute sees nothing';

  assert fn_series_update(ta,u,s1,'JEE Main 2027 Test Series','Sharper tagline','published',null,null);
  select * into r from fn_series_list(ta,s1,null,true);
  assert r.name = 'JEE Main 2027 Test Series' and r.status = 'published' and r.features[2] = 'Rank and percentile', 'optional fields kept: ' || r::text;
  assert not fn_series_update(ta,u,gen_random_uuid(),'x y z','','draft',null,null), 'unknown series';
  assert not fn_series_update(tb,u,s1,'Hacked','','draft',null,null), 'another institute cannot change it';

  assert fn_series_update_pricing(ta,u,s1,2499,4999,18,3);
  select * into r from fn_series_list(ta,s1,null,false);
  assert r.price = 2499 and r.validity_months = 18 and r.free_test_count = 3, r::text;

  failed := false;
  begin perform fn_series_update_pricing(ta,u,s1,5000,4999,12,0); exception when check_violation then failed := true; end;
  assert failed, 'price above mrp was accepted';

  failed := false;
  begin perform fn_series_create(ta,u,gen_random_uuid(),'no-such-exam','x','Some name','',null,null,1,1,1,0); exception when sqlstate 'PK021' then failed := true; end;
  assert failed, 'unknown exam was accepted';

  assert (select count(*) from fn_series_options(ta)) = 2;
  assert (select count(*) from fn_series_summary(ta) where series_count = 2 and enrolments = 0 and earned_this_year = 0) = 1;
end $$;

\echo '=== 5.2 coupons'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000501'; c1 uuid := '00000000-0000-7000-8000-000000000511';
  r record; failed boolean;
begin
  perform set_config('app.tenant_id', ta::text, true);
  perform fn_coupons_create(ta,u,c1,s1,'  early10 ','percent',10,now()+interval '10 days',100);
  select * into r from fn_coupons_find(ta,'EARLY10');
  assert r.code = 'EARLY10' and r.series_id = s1 and r.kind = 'percent' and r.value = 10 and r.used_count = 0 and r.active, r::text;
  assert (select count(*) from fn_coupons_find(ta,'early10')) = 1, 'find is case blind';
  assert (select count(*) from fn_coupons_list(ta, array[s1])) = 1;
  assert (select count(*) from fn_coupons_find('00000000-0000-7000-8000-0000000000a2','EARLY10')) = 0;

  failed := false;
  begin perform fn_coupons_create(ta,u,gen_random_uuid(),s1,'EARLY10','amount',100,null,null); exception when unique_violation then failed := true; end;
  assert failed, 'duplicate code was accepted';
  failed := false;
  begin perform fn_coupons_create(ta,u,gen_random_uuid(),s1,'BIG95','percent',95,null,null); exception when check_violation then failed := true; end;
  assert failed, 'percent above 90 was accepted';
end $$;

\echo '=== 5.3 tests: save a draft with sections, rules and questions'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000501';
  t1 uuid := '00000000-0000-7000-8000-000000000601';
  sec1 uuid := '00000000-0000-7000-8000-000000000611'; sec2 uuid := '00000000-0000-7000-8000-000000000612';
  q1 uuid := gen_random_uuid(); q2 uuid := gen_random_uuid(); q3 uuid := gen_random_uuid();
  jsid uuid; jtid uuid; msid uuid; mtid uuid; r record; n int; sections jsonb;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select subject_id, topic_id into jsid, jtid from fn_taxonomy_resolve(ta,'jee','Physics','Gravitation');
  select subject_id, topic_id into msid, mtid from fn_taxonomy_resolve(ta,'jee','Mathematics','Quadratic Equations');
  perform fn_question_create(ta,q1,u,'jee',jsid,jtid,'numerical','easy','<p>P1</p>','P1',md5('P1'),'',4,0,5,0,null,null,null,'published','[]',null,null,null,null,null);
  perform fn_question_create(ta,q2,u,'jee',jsid,jtid,'numerical','easy','<p>P2</p>','P2',md5('P2'),'',4,0,6,0,null,null,null,'published','[]',null,null,null,null,null);
  perform fn_question_create(ta,q3,u,'jee',msid,mtid,'numerical','easy','<p>M1</p>','M1',md5('M1'),'',4,0,7,0,null,null,null,'published','[]',null,null,null,null,null);

  -- the question info routine reports subject and status, and drops ids that are not ours
  select count(*) into n from fn_tests_question_info(ta, array[q1,q2,q3,gen_random_uuid()]);
  assert n = 3, 'info rows ' || n;
  assert (select subject_name from fn_tests_question_info(ta, array[q3])) = 'Mathematics';
  assert (select count(*) from fn_tests_question_info('00000000-0000-7000-8000-0000000000a2', array[q1])) = 0;

  sections := jsonb_build_array(
    jsonb_build_object('id', sec1, 'name', 'Physics', 'subject_name', 'Physics', 'display_order', 1, 'question_count', 2,
      'duration_minutes', null, 'max_attempt_questions', null,
      'rules', jsonb_build_array(jsonb_build_object('question_type','numerical','marks_correct',4,'marks_negative',0,'unattempted_marks',0,'partial_marking',false,'partial_marks_per_option',null)),
      'question_ids', jsonb_build_array(q2, q1)),
    jsonb_build_object('id', sec2, 'name', 'Mathematics', 'subject_name', 'Mathematics', 'display_order', 2, 'question_count', 2,
      'rules', jsonb_build_array(jsonb_build_object('question_type','single','marks_correct',4,'marks_negative',1)),
      'question_ids', jsonb_build_array(q3)));

  assert fn_tests_save(ta,u,t1,true,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'series',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,null);

  select * into r from fn_tests_get(ta,t1);
  assert r.name = 'JEE Main 2027 · Full Test 01' and r.status = 'draft' and r.stored_status = 'draft' and r.family = 'jee', r::text;
  assert r.question_count = 4 and r.total_marks = 16 and r.languages = array['en','hi'] and r.series_name = 'JEE Main 2027 Test Series', r::text;
  assert r.shuffle_questions and r.warn_on_tab_switch and r.tab_switch_limit = 3 and not r.allow_pause and r.registered = 0, r::text;

  assert (select count(*) from fn_tests_sections(ta,t1)) = 2;
  assert (select name from fn_tests_sections(ta,t1) where display_order = 2) = 'Mathematics';
  assert (select count(*) from fn_tests_section_rules(ta,t1)) = 2;
  assert (select marks_negative from fn_tests_section_rules(ta,t1) where question_type = 'single') = 1;

  -- questions come back in section order, then in the order they were sent
  assert (select count(*) from fn_tests_questions(ta,t1)) = 3;
  assert (select stem_preview from fn_tests_questions(ta,t1) where section_id = sec1 and display_order = 1) = 'P2';
  assert (select stem_preview from fn_tests_questions(ta,t1) where section_id = sec1 and display_order = 2) = 'P1';
  assert (select used_in_tests from fn_tests_questions(ta,t1) where id = q1) = 1, 'used in tests';
  assert (select used_in_tests from fn_question_usage(ta,q1)) = 1;

  -- batches: saved with the test, read back, replaced on the next save
  declare b1 uuid := '00000000-0000-7000-8000-0000000000d1'; b2 uuid := '00000000-0000-7000-8000-0000000000d2';
  begin
    assert fn_batches_create(ta,b1,u,'Test batch one','jee','','',30,0,current_date,null) = 'ok';
    assert fn_batches_create(ta,b2,u,'Test batch two','jee','','',30,0,current_date,null) = 'ok';
    perform fn_tests_save(ta,u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'batches',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,array[b1,b2,b1]);
    assert (select count(*) from fn_tests_batch_ids(ta,t1)) = 2, 'batch ids are distinct';
    perform fn_tests_save(ta,u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'series',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,null);
    assert (select count(*) from fn_tests_batch_ids(ta,t1)) = 0, 'a save with no batches clears them';

    -- only batches of this institute: not one of another institute, not an unknown one, not a deleted one
    declare
      b3 uuid := '00000000-0000-7000-8000-0000000000d3'; b4 uuid := '00000000-0000-7000-8000-0000000000d4';
      tb uuid := '00000000-0000-7000-8000-0000000000a2'; bad uuid; refused integer := 0;
    begin
      assert fn_batches_create(ta,b4,u,'Test batch gone','jee','','',30,0,current_date,null) = 'ok';
      perform fn_tests_save(ta,u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'batches',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,array[b1,b4]);
      update batches set deleted_at = now() where id = b4;
      perform fn_tests_save(ta,u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'batches',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,array[b1,b4]);
      assert (select count(*) from fn_tests_batch_ids(ta,t1)) = 2, 'a batch deleted later does not stop the test from being saved';
      perform fn_tests_save(ta,u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'batches',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,array[b1]);

      perform set_config('app.tenant_id', tb::text, true);
      insert into batches (id, tenant_id, name, family, seats, fee_per_student, starts_on) values (b3, tb, 'Batch of the other institute', 'jee', 10, 0, current_date);
      perform set_config('app.tenant_id', ta::text, true);
      foreach bad in array array[b3, b4, gen_random_uuid()] loop
        begin
          perform fn_tests_save(ta,u,t1,false,s1,'jee-main','Must not be saved','full',180,4,16,'draft',null,null,false,'batches',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,array[b1,bad]);
        exception when sqlstate 'PK022' then refused := refused + 1; end;
      end loop;
      -- also in a call that sees every institute, where row-level security does not help
      perform set_config('app.platform', 'on', true);
      begin
        perform fn_tests_save(ta,u,t1,false,s1,'jee-main','Must not be saved','full',180,4,16,'draft',null,null,false,'batches',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,array[b3]);
      exception when sqlstate 'PK022' then refused := refused + 1; end;
      perform set_config('app.platform', 'off', true);
      assert refused = 4, 'batches refused: ' || refused;
      assert (select name from fn_tests_get(ta,t1)) <> 'Must not be saved', 'nothing of a refused save stays';
      assert (select array_agg(batch_id) from fn_tests_batch_ids(ta,t1)) = array[b1];

      perform set_config('app.tenant_id', tb::text, true);
      delete from test_batches where batch_id = b3;
      update batches set deleted_at = now() where id = b3;
      perform set_config('app.tenant_id', ta::text, true);
      perform fn_tests_save(ta,u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'draft',null,null,false,'series',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',sections,null);
    end;
    assert (select count(*) from fn_tests_batch_ids('00000000-0000-7000-8000-0000000000a2',t1)) = 0;
  end;

  -- unknown test on update is reported, not raised
  assert not fn_tests_save(ta,u,gen_random_uuid(),false,s1,'jee-main','Nobody home','full',180,1,4,'draft',null,null,false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null);
end $$;

\echo '=== 5.4 tests: update replaces sections, add questions, list and filters'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000501';
  t1 uuid := '00000000-0000-7000-8000-000000000601'; t2 uuid := '00000000-0000-7000-8000-000000000602';
  sec1 uuid := '00000000-0000-7000-8000-000000000611'; sec2 uuid := '00000000-0000-7000-8000-000000000612';
  q4 uuid := gen_random_uuid(); msid uuid; mtid uuid; r record; n int;
  opens timestamptz := now() + interval '3 days';
begin
  perform set_config('app.tenant_id', ta::text, true);
  select subject_id, topic_id into msid, mtid from fn_taxonomy_resolve(ta,'jee','Mathematics','Quadratic Equations');
  perform fn_question_create(ta,q4,u,'jee',msid,mtid,'numerical','easy','<p>M2</p>','M2',md5('M2'),'',4,0,8,0,null,null,null,'published','[]',null,null,null,null,null);

  assert fn_tests_add_questions(ta,u,t1,array[sec2],array[q4],'draft');
  assert (select count(*) from fn_tests_questions(ta,t1)) = 4;
  assert (select display_order from fn_tests_questions(ta,t1) where id = q4) = 2, 'appended after the first maths question';
  -- the same question twice is ignored, not doubled
  assert fn_tests_add_questions(ta,u,t1,array[sec2],array[q4],'draft');
  assert (select count(*) from fn_tests_questions(ta,t1)) = 4;
  assert not fn_tests_add_questions(ta,u,gen_random_uuid(),array[sec2],array[q4],'draft');
  assert not fn_tests_add_questions('00000000-0000-7000-8000-0000000000a2',u,t1,array[sec2],array[q4],'draft'), 'other institute';

  -- schedule: update with a date three days ahead
  assert fn_tests_save(ta,u,t1,false,s1,'jee-main','JEE Main 2027 · Full Test 01','full',180,4,16,'scheduled',opens,opens + interval '180 minutes',false,'series',array['en','hi'],'overall',true,true,true,3,true,false,1,'immediate',
    (select jsonb_agg(jsonb_build_object('id', s.id, 'name', s.name, 'subject_name', s.subject_name, 'display_order', s.display_order, 'question_count', s.question_count,
       'rules', '[]'::jsonb,
       'question_ids', (select coalesce(jsonb_agg(q.id order by q.display_order), '[]'::jsonb) from fn_tests_questions(ta,t1) q where q.section_id = s.id)) order by s.display_order)
     from fn_tests_sections(ta,t1) s), null, 'approved');
  select * into r from fn_tests_get(ta,t1);
  assert r.status = 'scheduled' and r.opens_at = opens, r::text;
  assert (select count(*) from fn_tests_questions(ta,t1)) = 4, 'questions survived the replace';
  assert (select count(*) from fn_tests_section_rules(ta,t1)) = 0, 'rules were replaced by what was sent';

  -- a second, draft test with no date, in no series
  assert fn_tests_save(ta,u,t2,true,null,'neet-ug','NEET practice','chapter',60,0,0,'draft',null,null,false,'free',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null);

  select count(*) into n from fn_tests_list(ta,null,null,null,0,10);
  assert n = 2, 'list ' || n;
  assert (select id from fn_tests_list(ta,null,null,null,0,10) limit 1) = t1, 'dated test first, undated draft last';
  assert (select total_count from fn_tests_list(ta,null,null,null,0,1)) = 2, 'total is not the page size';
  assert (select count(*) from fn_tests_list(ta,null,null,null,5,10)) = 0, 'past the end is empty';
  assert (select count(*) from fn_tests_list(ta,'draft',null,null,0,10)) = 1;
  assert (select count(*) from fn_tests_list(ta,'scheduled',null,null,0,10)) = 1;
  assert (select count(*) from fn_tests_list(ta,'ended',null,null,0,10)) = 0;
  assert (select count(*) from fn_tests_list(ta,null,s1,null,0,10)) = 1;
  assert (select count(*) from fn_tests_list(ta,null,null,'FULL test',0,10)) = 1, 'search is case blind';
  assert (select count(*) from fn_tests_list(ta,null,null,'100%',0,10)) = 0, 'search is not a pattern';
  select * into r from fn_tests_list(ta,null,null,'full',0,10);
  assert r.total_questions = 4 and r.added_questions = 4 and r.series_name = 'JEE Main 2027 Test Series' and r.exam_code = 'jee-main', r::text;
  assert (select count(*) from fn_tests_list(tb,null,null,null,0,10)) = 0, 'other institute sees nothing';
  assert not exists (select 1 from fn_tests_get(tb,t1)), 'other institute cannot read the test';
end $$;

\echo '=== 5.5 series list reflects its tests'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; s1 uuid := '00000000-0000-7000-8000-000000000501'; r record;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select * into r from fn_series_list(ta,s1,null,false);
  assert r.test_count = 1 and r.full_count = 1 and r.chapter_count = 0, r::text;
  assert r.languages = array['en','hi'], r::text;
  assert r.starts_at is not null and r.next_test_at is null, 'not started: starts_at is set, next_test_at is not';
  assert (select count(*) from fn_series_tests(ta,s1)) = 1;
  assert (select question_count from fn_series_tests(ta,s1)) = 4;
end $$;

\echo '=== 5.6 status follows the clock: live, then closed, and the job saves it'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; s1 uuid := '00000000-0000-7000-8000-000000000501';
  t1 uuid := '00000000-0000-7000-8000-000000000601'; r record; n int;
begin
  perform set_config('app.tenant_id', ta::text, true);
  -- time passes: the window opened an hour ago
  update tests set opens_at = now() - interval '1 hour', closes_at = now() + interval '2 hours' where id = t1;
  assert (select status from fn_tests_get(ta,t1)) = 'live', 'effective status is live';
  assert (select stored_status from fn_tests_get(ta,t1)) = 'scheduled', 'nothing saved yet';
  assert (select count(*) from fn_tests_list(ta,'live',null,null,0,10)) = 1;
  assert (select id from fn_tests_list(ta,null,null,null,0,10) limit 1) = t1, 'live first';

  perform set_config('app.platform','on',true);
  select count(*) into n from fn_tests_sync_status();
  assert n = 1, 'one test went live, got ' || n;
  assert (select stored_status from fn_tests_get(ta,t1)) = 'live';
  select count(*) into n from fn_tests_sync_status();
  assert n = 0, 'second run changes nothing, got ' || n;

  select * into r from fn_series_list(ta,s1,null,false);
  assert r.starts_at is null, 'started: no starts_at';

  update tests set opens_at = now() - interval '5 hours', closes_at = now() - interval '2 hours' where id = t1;
  assert (select status from fn_tests_get(ta,t1)) = 'closed';
  assert (select count(*) from fn_tests_list(ta,'ended',null,null,0,10)) = 1;
  select * into r from fn_tests_sync_status();
  assert r.new_status = 'closed' and r.test_id = t1, r::text;
  assert (select stored_status from fn_tests_get(ta,t1)) = 'closed';
end $$;

\echo '=== 5.7 an open test is frozen: the routines and the triggers refuse changes'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000501'; t1 uuid := '00000000-0000-7000-8000-000000000601';
  sec1 uuid := '00000000-0000-7000-8000-000000000611'; q uuid; failed boolean;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select id into q from fn_tests_questions(ta,t1) limit 1;

  failed := false;
  begin perform fn_tests_save(ta,u,t1,false,s1,'jee-main','Renamed','full',180,4,16,'draft',null,null,false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null);
  exception when sqlstate 'PK020' then failed := true; end;
  assert failed, 'save on a closed test was accepted';

  failed := false;
  begin perform fn_tests_add_questions(ta,u,t1,array[sec1],array[gen_random_uuid()],'draft');
  exception when sqlstate 'PK020' then failed := true; end;
  assert failed, 'add questions to a closed test was accepted';

  failed := false;
  begin delete from test_questions where test_id = t1; exception when sqlstate 'PK020' then failed := true; end;
  assert failed, 'trigger let a question be removed';

  failed := false;
  begin update test_sections set question_count = 3 where test_id = t1; exception when sqlstate 'PK020' then failed := true; end;
  assert failed, 'trigger let a section change';

  failed := false;
  begin insert into test_section_rules (tenant_id, section_id, question_type, marks_correct) values (ta, sec1, 'multiple', 4);
  exception when sqlstate 'PK020' then failed := true; end;
  assert failed, 'trigger let a rule be added';
  assert (select count(*) from fn_tests_questions(ta,t1)) = 4, 'nothing was lost';
end $$;

\echo '=== 5.8 access: free tests, subscriptions, extend, revoke, expire'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000501'; s2 uuid := '00000000-0000-7000-8000-000000000502';
  t1 uuid := '00000000-0000-7000-8000-000000000601'; t3 uuid := '00000000-0000-7000-8000-000000000603'; t4 uuid := '00000000-0000-7000-8000-000000000604';
  st uuid := '00000000-0000-7000-8000-000000000701'; r record;
begin
  perform set_config('app.tenant_id', ta::text, true);
  perform fn_students_create(ta, st, 'kid@kota.in', 'kid@kota.in', 'Kid', null, 'Kota');
  assert (select count(*) from fn_students_find_by_emails(ta, array['kid@kota.in','nobody@kota.in'])) = 1;
  assert (select count(*) from fn_students_find_by_emails(ta, array['t1@kota.in'])) = 0, 'a teacher is not a student';
  assert (select count(*) from fn_students_find_by_emails(tb, array['kid@kota.in'])) = 0;

  -- two more tests in the series, scheduled in the future: t3 opens first, t4 later. free_test_count is 3 and t1 is the oldest.
  perform fn_tests_save(ta,u,t3,true,s1,'jee-main','Full Test 02','full',180,0,0,'scheduled',now()+interval '2 days',now()+interval '2 days 3 hours',false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null,'approved');
  perform fn_tests_save(ta,u,t4,true,s1,'jee-main','Full Test 03','full',180,0,0,'scheduled',now()+interval '9 days',now()+interval '9 days 3 hours',false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null,'approved');

  -- free_test_count 3 and three tests in the series: all free
  assert (select is_free from fn_tests_access_context(ta,t1,st));
  assert (select is_free from fn_tests_access_context(ta,t4,st));
  assert fn_series_update_pricing(ta,u,s1,2499,4999,18,1);
  assert (select is_free from fn_tests_access_context(ta,t1,st)), 'oldest test is free';
  assert not (select is_free from fn_tests_access_context(ta,t3,st)), 'second test is not free';
  assert (select subscription_valid_until from fn_tests_access_context(ta,t3,st)) is null;
  assert not (select in_batch from fn_tests_access_context(ta,t3,st));
  assert (select status from fn_tests_access_context(ta,t3,st)) = 'scheduled';

  select * into r from fn_subscriptions_grant(ta,u,st,s1,'manual',null,null,0,now(),now()+interval '30 days');
  assert r.id is not null and not r.extended, r::text;
  assert (select subscription_valid_until from fn_tests_access_context(ta,t3,st)) is not null, 'subscription is seen';
  assert (select enrolled from fn_series_list(ta,s1,null,false)) = 1;

  select * into r from fn_subscriptions_grant(ta,u,st,s1,'purchase',null,null,2499,now(),now()+interval '10 days');
  assert r.extended, 'second grant extends';
  assert r.valid_until > now() + interval '29 days', 'end date never moves in: ' || r.valid_until;
  select * into r from fn_subscriptions_grant(ta,u,st,s1,'purchase',null,null,0,now(),now()+interval '60 days');
  assert r.valid_until > now() + interval '59 days', 'end date moved out';
  assert (select count(*) from series_subscriptions where student_id = st and series_id = s1 and status = 'active') = 1, 'one active row';
  assert (select earned_this_year from fn_series_summary(ta)) = 0, 'a manual grant earns nothing';

  -- not a student of this institute, or a series of another institute
  assert not exists (select 1 from fn_subscriptions_grant(ta,u,gen_random_uuid(),s1,'manual',null,null,0,now(),now()+interval '1 day'));
  assert not exists (select 1 from fn_subscriptions_grant(ta,u,u,s1,'manual',null,null,0,now(),now()+interval '1 day')), 'an admin is not a student';
  assert not exists (select 1 from fn_subscriptions_grant(ta,u,st,gen_random_uuid(),'manual',null,null,0,now(),now()+interval '1 day'));

  assert fn_subscriptions_revoke(ta,st,s1);
  assert (select subscription_valid_until from fn_tests_access_context(ta,t3,st)) is null, 'revoked';
  assert not fn_subscriptions_revoke(ta,st,s1), 'nothing left to revoke';

  -- expire: grant again, move the end into the past, run the job
  perform fn_subscriptions_grant(ta,u,st,s1,'purchase',null,null,2499,now() - interval '40 days',now() + interval '1 day');
  update series_subscriptions set valid_until = now() - interval '1 minute' where student_id = st and status = 'active';
  assert (select subscription_valid_until from fn_tests_access_context(ta,t3,st)) is null, 'past the end date';
  perform set_config('app.platform','on',true);
  call sp_subscriptions_expire();
  assert (select count(*) from series_subscriptions where student_id = st and status = 'expired') = 1;
  assert (select earned_this_year from fn_series_summary(ta)) = 2499;
  perform set_config('app.platform','off',true);

  assert not exists (select 1 from fn_tests_access_context(tb,t1,st)), 'other institute';
end $$;
\echo 'MODULE 3 OK'

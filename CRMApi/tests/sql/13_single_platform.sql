\set ON_ERROR_STOP on
\pset pager off
-- One platform: the platform row, the roles, checking a test before it goes live, previous-year papers, visitors who have not signed
-- in, and what the SuperAdmin can delete and bring back. Runs as the application role, after 01_content.sql (institutes Kota and Pune).

\echo '=== 13.1 the platform row: made once, and the oldest one is the platform'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1';
  r record; n int;
begin
  perform set_config('app.platform','on',true);
  select count(*) into n from tenants;
  select * into r from fn_platform_ensure(gen_random_uuid(),'other','Other','Other','x@x.in','1 Rd','Pune','27','411001');
  assert (select count(*) from tenants) = n, 'there is a platform already, so none is made';
  assert r.id = (select id from fn_platform_get()), 'the same row both ways';
  assert (select count(*) from fn_platform_get()) = 1;
  assert r.id = (select id from tenants where deleted_at is null order by created_at, id limit 1);
end $$;

\echo '=== 13.2 roles: the old name is refused, a SuperAdmin belongs to the platform, the last Admin can be removed'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1';
  sa uuid := '00000000-0000-7000-8000-000000001301'; a2 uuid := '00000000-0000-7000-8000-000000001302';
  failed boolean := false;
begin
  perform set_config('app.platform','on',true);
  begin insert into users (tenant_id,email,email_key,full_name,role) values (ta,'old@k.in','old@k.in','Old','InstituteAdmin');
  exception when check_violation then failed := true; end;
  assert failed, 'InstituteAdmin is gone';

  assert fn_users_create_superadmin(ta,sa,'boss@k.in','boss@k.in','Boss') = sa;
  assert (select tenant_id from users where id = sa) = ta;
  assert not exists (select 1 from fn_staff_get(ta,sa)), 'the staff routines do not touch a SuperAdmin';
  assert not fn_staff_remove(ta,sa), 'and cannot remove one';

  perform fn_staff_create(ta,a2,'second@k.in','second@k.in','Second Admin','Admin','All');
  assert (select role from fn_staff_get(ta,a2)) = 'Admin';
  assert fn_staff_remove(ta,a2);
end $$;

\echo '=== 13.3 the checking: every step, every refusal, and the table itself refuses an unapproved live test'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1'; tch uuid := '00000000-0000-7000-8000-0000000000c1';
  s1 uuid := '00000000-0000-7000-8000-000000001310'; t1 uuid := '00000000-0000-7000-8000-000000001311';
  r record; failed boolean := false; t0 timestamptz := now();
begin
  perform set_config('app.tenant_id', ta::text, true);
  perform fn_series_create(ta,u,s1,'jee-main','flow-series','Flow series','','',null,100,100,12,0);
  assert fn_tests_save(ta,tch,t1,true,s1,'jee-main','Flow test','full',60,0,0,'draft',null,null,false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null);
  select * into r from fn_tests_get(ta,t1);
  assert r.review_status = 'draft' and r.review_note is null, r::text;

  assert fn_tests_publish(ta,tch,t1,t0,null,t0) = 'not_approved', 'a draft cannot go live';
  begin update tests set status = 'live', opens_at = t0 where id = t1;
  exception when check_violation then failed := true; end;
  assert failed, 'not even directly';

  assert fn_tests_review(ta,u,t1,'approve',null,t0) = 'wrong_state', 'only a test that was sent can be approved';
  assert fn_tests_review(tb,u,t1,'submit',null,t0) = 'not_found', 'another institute';
  assert fn_tests_review(ta,tch,t1,'nonsense',null,t0) = 'unknown_action';
  assert fn_tests_review(ta,tch,t1,'submit',null,t0) = 'ok';
  assert fn_tests_review(ta,tch,t1,'submit',null,t0) = 'wrong_state', 'twice';
  assert fn_tests_publish(ta,tch,t1,t0,null,t0) = 'not_approved', 'sent is not approved';
  assert (select count(*) from fn_tests_list(ta,'to-check',null,null,0,50) where id = t1) = 1;

  assert fn_tests_review(ta,u,t1,'request-changes','  Question 3 is wrong ',t0) = 'ok';
  select * into r from fn_tests_get(ta,t1);
  assert r.review_status = 'changes-requested' and r.review_note = 'Question 3 is wrong' and r.reviewed_by_name = 'Kota Owner', r::text;
  assert fn_tests_review(ta,tch,t1,'submit',null,t0) = 'ok';
  assert (select review_note from fn_tests_get(ta,t1)) is null, 'the old note is gone';
  assert fn_tests_review(ta,u,t1,'approve',null,t0) = 'ok';
  assert (select count(*) from fn_tests_list(ta,'approved',null,null,0,50) where id = t1) = 1;

  -- a teacher's change to an approved test: the service sends 'draft'
  assert fn_tests_save(ta,tch,t1,false,s1,'jee-main','Flow test 2','full',60,0,0,'draft',null,null,false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null,'draft');
  assert fn_tests_publish(ta,tch,t1,t0,null,t0) = 'not_approved', 'a changed test is checked again';
  assert fn_tests_review(ta,tch,t1,'submit',null,t0) = 'ok' and fn_tests_review(ta,u,t1,'approve',null,t0) = 'ok';

  -- scheduled, then taken back, then live with no end
  assert fn_tests_publish(ta,tch,t1,t0 + interval '2 days',null,t0) = 'ok';
  assert (select status from fn_tests_get(ta,t1)) = 'scheduled';
  assert fn_tests_review(ta,u,t1,'request-changes','Stop',t0) = 'ok';
  assert (select stored_status from fn_tests_get(ta,t1)) = 'draft', 'taking the approval back also takes it off the calendar';
  assert fn_tests_review(ta,tch,t1,'submit',null,t0) = 'ok' and fn_tests_review(ta,u,t1,'approve',null,t0) = 'ok';
  assert fn_tests_publish(ta,tch,t1,t0 - interval '1 second',null,t0) = 'ok';
  select * into r from fn_tests_get(ta,t1);
  assert r.status = 'live' and r.closes_at is null, r::text;
  assert fn_tests_publish(ta,tch,t1,t0,null,t0) = 'open' and fn_tests_review(ta,u,t1,'request-changes','x',t0) = 'open', 'live is live';

  assert fn_tests_close(tb,u,t1,t0) = 'not_found';
  assert fn_tests_close(ta,u,t1,t0) = 'ok';
  assert (select stored_status from fn_tests_get(ta,t1)) = 'closed';
  assert fn_tests_close(ta,u,t1,t0) = 'not_live';
end $$;

\echo '=== 13.4 previous-year papers are free, and cannot have a price'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  py uuid := '00000000-0000-7000-8000-000000001320'; paid uuid := '00000000-0000-7000-8000-000000001321';
  q uuid; subj text; sec jsonb; i int; t uuid; failed boolean := false; t0 timestamptz := now();
begin
  perform set_config('app.tenant_id', ta::text, true);
  begin perform fn_series_create(ta,u,gen_random_uuid(),'jee-main','py-priced','Priced','','',null,10,10,12,0,'previous-year');
  exception when check_violation then failed := true; end;
  assert failed, 'a price on a previous-year series was accepted';

  perform fn_series_create(ta,u,py,'jee-main','py-papers','PY papers','','',null,0,0,12,0,'previous-year');
  perform fn_series_create(ta,u,paid,'jee-main','paid-series','Paid series','','',null,100,100,12,0);
  assert (select kind from fn_series_list(ta,py,null,false)) = 'previous-year' and (select kind from fn_series_list(ta,paid,null,false)) = 'test-series';

  select x.id, s.name into q, subj from questions x join subjects s on s.id = x.subject_id
  where x.tenant_id = ta and x.family = 'jee' and x.deleted_at is null order by x.question_no limit 1;
  for i in 1..7 loop
    t := ('00000000-0000-7000-8000-00000000133' || i)::uuid;
    sec := jsonb_build_array(jsonb_build_object('id',gen_random_uuid(),'name','A','subject_name',subj,'display_order',1,'question_count',1,'rules','[]'::jsonb,'question_ids',jsonb_build_array(q)));
    -- papers 1 to 6 are previous-year papers, 7 is in the paid series
    perform fn_tests_save(ta,u,t,true,case when i = 7 then paid else py end,'jee-main','Paper ' || i,'full',60,1,4,'draft',null,null,false,'series',array['en'],'overall',true,true,true,3,true,false,3,'immediate',sec,null,'approved');
    assert fn_tests_publish(ta,u,t,t0 - interval '1 hour',null,t0) = 'ok';
  end loop;
end $$;

\echo '=== 13.5 a visitor: the same browser is the same visitor, five papers, no paid test, no place in the ranks'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  py uuid := '00000000-0000-7000-8000-000000001320';
  g uuid := '00000000-0000-7000-8000-000000001340'; r record; a uuid; i int; t uuid; t0 timestamptz := now();
begin
  perform set_config('app.tenant_id', ta::text, true);
  select * into r from fn_guests_open(ta,null,g,'\x01'::bytea,'203.0.113.9',t0);
  assert r.user_id = g and r.is_new and r.used = 0 and r.paper_limit = 5, r::text;
  select * into r from fn_guests_open(ta,'\x01'::bytea,gen_random_uuid(),'\x02'::bytea,null,t0);
  assert r.user_id = g and not r.is_new, 'the same key is the same visitor';
  assert (select count(*) from guests) = 1;

  -- a draft previous-year series is not open to anyone yet
  assert not (select is_free from fn_tests_access_context(ta,'00000000-0000-7000-8000-000000001331',g));
  assert (select code from fn_attempts_start(ta,'00000000-0000-7000-8000-000000001331',g,'en',t0)) = 'guest_not_allowed';
  perform fn_series_update(ta,u,py,'PY papers',null,'published',null,null);
  assert (select is_free from fn_tests_access_context(ta,'00000000-0000-7000-8000-000000001331',g));
  assert not (select is_free from fn_tests_access_context(ta,'00000000-0000-7000-8000-000000001337',g));

  assert (select code from fn_attempts_start(ta,'00000000-0000-7000-8000-000000001337',g,'en',t0)) = 'guest_not_allowed', 'a paid test';
  for i in 1..5 loop
    t := ('00000000-0000-7000-8000-00000000133' || i)::uuid;
    select * into r from fn_attempts_start(ta,t,g,'en',t0);
    assert r.code = 'ok', i || ' ' || r::text;
    if i = 1 then a := r.attempt_id; end if;
  end loop;
  assert (select code from fn_attempts_start(ta,'00000000-0000-7000-8000-000000001336',g,'en',t0)) = 'guest_limit', 'the sixth paper';
  assert (select code from fn_attempts_start(ta,'00000000-0000-7000-8000-000000001332',g,'en',t0)) = 'resumed', 'a running paper goes on';
  assert (select used from fn_guests_open(ta,'\x01'::bytea,gen_random_uuid(),'\x03'::bytea,null,t0)) = 5;

  assert (select code from fn_attempts_submit(ta,a,g,'[]',0,'student',t0 + interval '5 minutes')) = 'ok';
  assert (select code from fn_attempts_start(ta,'00000000-0000-7000-8000-000000001331',g,'en',t0 + interval '6 minutes')) = 'ok', 'the same paper again is not a sixth paper';
  select * into r from fn_results_save(ta,a,'{"score":4,"maxScore":4,"marksGained":4,"marksLost":0,"totalQuestions":1,"attempted":1,"correct":1,"partial":0,"wrong":0,"skipped":0,"accuracy":100}','[]','[]',t0);
  assert r.code = 'ok' and not r.is_ranked, 'a visitor takes no place: ' || r::text;
  assert (select p.code from fn_results_position(ta,a,'all-india') p) = 'ok', 'but sees one';

  assert not exists (select 1 from fn_platform_items(ta,'people','guest',false,0,50)), 'visitors are not listed as people';
end $$;
do $$
begin
  perform set_config('app.tenant_id','00000000-0000-7000-8000-0000000000a2',true);
  assert (select count(*) from guests) = 0, 'row-level security: another institute sees no visitors';
end $$;

\echo '=== 13.6 the SuperAdmin deletes and brings back'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  py uuid := '00000000-0000-7000-8000-000000001320'; p1 uuid := '00000000-0000-7000-8000-000000001331';
  sa uuid := '00000000-0000-7000-8000-000000001301'; tch uuid := '00000000-0000-7000-8000-000000001350';
  r record; n int; t0 timestamptz := now();
begin
  perform set_config('app.tenant_id', ta::text, true);
  assert fn_platform_delete(ta,'people',sa,t0) = 'protected', 'a SuperAdmin is never deleted';
  assert fn_platform_delete(ta,'receipts',gen_random_uuid(),t0) = 'unknown_kind', 'the books have no delete';
  assert fn_platform_delete(ta,'tests',gen_random_uuid(),t0) = 'not_found';
  assert fn_platform_delete(tb,'tests',p1,t0) = 'not_found', 'another institute';

  perform fn_staff_create(ta,tch,'gone@k.in','gone@k.in','Gone Teacher','Teacher','Physics');
  assert fn_platform_delete(ta,'people',tch,t0) = 'ok';
  assert not exists (select 1 from fn_auth_get_account(tch)), 'cannot sign in any more';
  assert exists (select 1 from fn_platform_items(ta,'people','gone teacher',true,0,10)), 'listed among the deleted';
  assert not exists (select 1 from fn_platform_items(ta,'people','gone teacher',false,0,10));
  -- the address was given to someone else meanwhile
  perform fn_staff_create(ta,gen_random_uuid(),'gone@k.in','gone@k.in','New Person','Teacher','Physics');
  assert fn_platform_restore(ta,'people',tch) = 'conflict';
  assert (select deleted_at from users where id = tch) is not null, 'a refused restore changes nothing';

  select count(*) into n from tests where series_id = py and deleted_at is null;
  assert fn_platform_delete(ta,'tests',p1,t0) = 'ok';
  assert fn_platform_delete(ta,'series',py,t0 + interval '1 minute') = 'ok';
  assert (select count(*) from tests where series_id = py and deleted_at is null) = 0;
  assert fn_platform_restore(ta,'series',py) = 'ok';
  assert (select count(*) from tests where series_id = py and deleted_at is null) = n - 1, 'the test deleted earlier stays deleted';
  assert fn_platform_restore(ta,'tests',p1) = 'ok' and fn_platform_restore(ta,'tests',p1) = 'not_found';

  select * into r from fn_platform_items(ta,'tests',null,false,0,2);
  assert r.total_count >= 7 and (select count(*) from fn_platform_items(ta,'tests',null,false,0,2)) = 2, 'paged, with a total';
  assert (select count(*) from fn_platform_items(tb,'tests','Paper',false,0,10)) = 0;
  assert (select count(*) from fn_platform_items(ta,'nonsense',null,false,0,10)) = 0;

  select * into r from fn_platform_overview(ta,t0);
  assert r.previous_year_series = 1 and r.tests_live >= 7 and r.guests_this_week = 1 and r.teachers >= 3, r::text;
end $$;

\echo '=== 13.7 teacher applications: nothing until approved, one at a time, the document is kept apart and unchangeable'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1'; tch uuid := '00000000-0000-7000-8000-0000000000c1';
  p uuid := '00000000-0000-7000-8000-000000001360';
  a1 uuid := '00000000-0000-7000-8000-000000001361'; a2 uuid := '00000000-0000-7000-8000-000000001362';
  sub uuid; r record; failed boolean := false; t0 timestamptz := now();
begin
  perform set_config('app.tenant_id', ta::text, true);
  perform fn_students_create(ta,p,'apply@k.in','apply@k.in','Asha Rao',null,null);
  assert fn_teacher_applications_submit(ta,tch,gen_random_uuid(),'M.Sc.','Physics','',null,'d.pdf','application/pdf','\x255044462d'::bytea) = 'not_allowed', 'a teacher does not apply';
  assert fn_teacher_applications_submit(ta,p,a1,' M.Sc. Physics ','Physics','5 years','9820011199','degree.pdf','application/pdf','\x255044462d31'::bytea) = 'ok';
  assert (select role from users where id = p) = 'Applicant', 'waiting, with no access';
  assert not exists (select 1 from fn_staff_get(ta,p)), 'not staff yet';
  assert fn_teacher_applications_submit(ta,p,gen_random_uuid(),'M.Sc.','Physics','',null,'d.pdf','application/pdf','\x255044462d'::bytea) = 'already_pending';
  select * into r from fn_teacher_applications_mine(ta,p);
  assert r.status = 'pending' and r.qualification = 'M.Sc. Physics', r::text;
  select * into r from fn_teacher_applications_list(ta,'pending');
  assert r.id = a1 and r.file_name = 'degree.pdf' and r.file_size = 6 and r.email = 'apply@k.in', r::text;

  begin insert into teacher_documents values (gen_random_uuid(), ta, 'x.html', 'text/html', '\x00'::bytea);
  exception when check_violation or foreign_key_violation then failed := true; end;
  assert failed, 'a web page is not a degree';
  failed := false;
  begin update teacher_documents set file_name = 'other.pdf'; exception when insufficient_privilege then failed := true; end;
  assert failed, 'a document cannot be changed';
  failed := false;
  begin delete from teacher_documents; exception when insufficient_privilege then failed := true; end;
  assert failed, 'or deleted';

  assert fn_teacher_applications_decide(tb,u,a1,true,null,null,t0) = 'not_found', 'another institute';
  assert fn_teacher_applications_decide(ta,u,a1,false,'The document cannot be read',null,t0) = 'ok';
  assert (select role from users where id = p) = 'Student' and (select decision_note from fn_teacher_applications_mine(ta,p)) = 'The document cannot be read';
  assert fn_teacher_applications_decide(ta,u,a1,true,null,null,t0) = 'already_decided', 'a decision is final';

  select s.id into sub from subjects s where s.tenant_id = ta and s.family = 'jee' and s.name = 'Physics';
  assert fn_teacher_applications_submit(ta,p,a2,'M.Sc. Physics','Physics','',null,'degree.png','image/png','\x89504e47'::bytea) = 'ok', 'and can apply again';
  assert fn_teacher_applications_decide(ta,u,a2,true,null,array[sub],t0) = 'ok';
  assert (select role from fn_staff_get(ta,p)) = 'Teacher';
  assert (select count(*) from fn_teacher_subjects_list(ta,p)) = 1, 'with the subject that was picked';
  assert (select content from fn_teacher_applications_document(ta,a2)) = '\x89504e47'::bytea;
  assert not exists (select 1 from fn_teacher_applications_document(tb,a2)), 'the document stays in its own institute';
end $$;
do $$
begin
  perform set_config('app.tenant_id','00000000-0000-7000-8000-0000000000a2',true);
  assert (select count(*) from teacher_documents) = 0 and (select count(*) from teacher_applications) = 0, 'row-level security on both tables';
end $$;

\echo '=== 13.8 what the review asked for: versions, shared passages, admins, removed people'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1';
  u uuid := '00000000-0000-7000-8000-0000000000b1'; tch uuid := '00000000-0000-7000-8000-0000000000c1';
  s1 uuid := '00000000-0000-7000-8000-000000001310'; t2 uuid := '00000000-0000-7000-8000-000000001380';
  sec uuid := '00000000-0000-7000-8000-000000001381';
  a uuid := '00000000-0000-7000-8000-000000001382'; pq uuid; copy uuid := '00000000-0000-7000-8000-000000001383';
  own uuid := '00000000-0000-7000-8000-000000001384'; t0 timestamptz := now(); r record;
begin
  perform set_config('app.tenant_id', ta::text, true);

  -- an approval counts for the version that was read
  assert fn_tests_save(ta,tch,t2,true,s1,'jee-main','Version test','full',60,0,0,'draft',null,null,false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null);
  assert fn_tests_review(ta,tch,t2,'submit',null,t0) = 'ok';
  assert (select submitted_at from fn_tests_get(ta,t2)) = t0;
  assert fn_tests_save(ta,tch,t2,false,s1,'jee-main','Version test 2','full',60,0,0,'draft',null,null,false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null,'draft');
  assert fn_tests_review(ta,tch,t2,'submit',null,t0 + interval '1 minute') = 'ok';
  assert fn_tests_review(ta,u,t2,'approve',null,t0,t0) = 'changed', 'the first version was read, the second is there';
  assert fn_tests_review(ta,u,t2,'approve',null,t0,t0 + interval '1 minute') = 'ok';

  -- a copy of a passage question shares the passage, so it is protected as well
  select q.id into pq from questions q where q.tenant_id = ta and q.passage_id is not null and q.deleted_at is null and not fn_question_in_checked_test(ta,q.id) limit 1;
  assert pq is not null, 'the earlier files leave a passage question';
  assert fn_question_duplicate(ta,u,array[pq],array[copy]) = 1;
  assert not fn_question_in_checked_test(ta,copy);
  insert into test_sections (id, tenant_id, test_id, name, subject_name, question_count, display_order) values (sec, ta, t2, 'Any', 'Physics', 1, 1);
  insert into test_questions (tenant_id, test_id, section_id, question_id, display_order) values (ta, t2, sec, pq, 1);
  assert fn_question_in_checked_test(ta,pq) and fn_question_in_checked_test(ta,copy), 'the passage behind both is what was checked';

  -- an Admin makes and unmakes no Admin, whatever the service read a moment earlier
  perform fn_staff_create(ta,a,'third@k.in','third@k.in','Third','Teacher','All');
  assert not exists (select 1 from fn_staff_update(ta,a,'Admin','All',false)), 'cannot write themselves back';
  assert (select role from fn_staff_update(ta,a,'Admin','All',true)) = 'Admin';
  assert not exists (select 1 from fn_staff_update(ta,a,'Teacher','All',false)) and not fn_staff_remove(ta,a,false);
  assert (select area from fn_staff_update(ta,a,'Admin','Own area',false)) = 'Own area', 'their own area is theirs';

  -- a removed person is recognised
  assert not fn_auth_was_removed('third@k.in', null);
  assert fn_staff_remove(ta,a,true);
  assert fn_auth_was_removed('third@k.in', null);

  -- the owner signed in before the setting was made
  perform set_config('app.platform','on',true);
  perform fn_students_create(ta,own,'owner2@k.in','owner2@k.in','Owner Two',null,null);
  assert fn_users_create_superadmin(ta,gen_random_uuid(),'owner2@k.in','owner2@k.in','Owner Two') = own;
  assert (select role from users where id = own) = 'SuperAdmin';
end $$;

\set ON_ERROR_STOP on
\pset pager off
-- Module 4: attempts. Start, resume, the paper, saving answers, submitting, the clock, the sweep,
-- and the answer-key lock that attempts now cause.
-- Runs as the application role, after 01_content.sql has created the institutes and the taxonomy.
-- Every routine takes the time as a parameter, so these tests move time by passing a different p_now.

\echo '=== 6.1 fixtures: two students, a test with four questions, nothing locked yet'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000f11'; s2 uuid := '00000000-0000-7000-8000-000000000f12';
  t1 uuid := '00000000-0000-7000-8000-000000000f01';
  sec1 uuid := '00000000-0000-7000-8000-000000000f21'; sec2 uuid := '00000000-0000-7000-8000-000000000f22';
  qs uuid := '00000000-0000-7000-8000-000000000f31'; qm uuid := '00000000-0000-7000-8000-000000000f32';
  qn uuid := '00000000-0000-7000-8000-000000000f33'; qp uuid := '00000000-0000-7000-8000-000000000f34';
  qx uuid := '00000000-0000-7000-8000-000000000f35';
  jsid uuid; jtid uuid; opens timestamptz := now() + interval '1 hour'; sections jsonb;
  opts_s jsonb := '[{"key":"A","html":"<p>one</p>","correct":false,"ord":1},{"key":"B","html":"<p>two</p>","correct":true,"ord":2},{"key":"C","html":"<p>three</p>","correct":false,"ord":3},{"key":"D","html":"<p>four</p>","correct":false,"ord":4}]';
  opts_m jsonb := '[{"key":"A","html":"<p>one</p>","correct":true,"ord":1},{"key":"B","html":"<p>two</p>","correct":false,"ord":2},{"key":"C","html":"<p>three</p>","correct":true,"ord":3},{"key":"D","html":"<p>four</p>","correct":false,"ord":4}]';
begin
  perform set_config('app.tenant_id', ta::text, true);
  select subject_id, topic_id into jsid, jtid from fn_taxonomy_resolve(ta,'jee','Physics','Gravitation');
  perform fn_students_create(ta,s1,'ann@kota.in','ann@kota.in','Ann',null,'Kota');
  perform fn_students_create(ta,s2,'raj@kota.in','raj@kota.in','Raj',null,'Kota');

  perform fn_question_create(ta,qs,u,'jee',jsid,jtid,'single','easy','<p>Which one?</p>','Which one?',md5('att-s'),'<p>SECRET-SOLUTION</p>',4,1,null,null,null,null,null,'published',opts_s,null,null,null,null,null);
  perform fn_question_create(ta,qm,u,'jee',jsid,jtid,'multiple','easy','<p>Which ones?</p>','Which ones?',md5('att-m'),'<p>SECRET-SOLUTION</p>',4,2,null,null,null,null,null,'published',opts_m,null,null,null,null,null);
  perform fn_question_create(ta,qn,u,'jee',jsid,jtid,'numerical','easy','<p>How many?</p>','How many?',md5('att-n'),'<p>SECRET-SOLUTION</p>',4,0,12345.5,0.5,null,null,null,'published','[]',null,null,null,null,null);
  perform fn_question_create(ta,qp,u,'jee',jsid,jtid,'passage','easy','<p>From the passage?</p>','From the passage?',md5('att-p'),'<p>SECRET-SOLUTION</p>',3,1,null,null,'https://example.in/fig.png','A figure',null,'published',opts_s,gen_random_uuid(),'The passage','<p>Read this first</p>',null,null);
  perform fn_question_create(ta,qx,u,'jee',jsid,jtid,'single','easy','<p>Not in any test</p>','Not in any test',md5('att-x'),'',4,1,null,null,null,null,null,'published',opts_s,null,null,null,null,null);

  sections := jsonb_build_array(
    jsonb_build_object('id', sec1, 'name', 'Physics', 'subject_name', 'Physics', 'display_order', 1, 'question_count', 2,
      'rules', jsonb_build_array(
        jsonb_build_object('question_type','single','marks_correct',4,'marks_negative',1,'unattempted_marks',0,'partial_marking',false,'partial_marks_per_option',null),
        jsonb_build_object('question_type','multiple','marks_correct',4,'marks_negative',2,'unattempted_marks',0,'partial_marking',true,'partial_marks_per_option',1)),
      'question_ids', jsonb_build_array(qs, qm)),
    jsonb_build_object('id', sec2, 'name', 'Mixed', 'subject_name', 'Physics', 'display_order', 2, 'question_count', 2,
      'rules', jsonb_build_array(
        jsonb_build_object('question_type','numerical','marks_correct',4,'marks_negative',0,'unattempted_marks',0,'partial_marking',false,'partial_marks_per_option',null)),
      'question_ids', jsonb_build_array(qn, qp)));
  -- max 2 attempts, grace 10 seconds, three tab switches allowed
  assert fn_tests_save(ta,u,t1,true,null,'jee-main','Attempts test one','full',60,4,15,'scheduled',opens,opens + interval '6 hours',false,'free',array['en','hi'],'overall',true,true,true,3,true,false,2,'immediate',sections,null,'approved');
  -- a different mark for one question, set the way the test builder does
  update test_questions set marks_correct = 5 where test_id = t1 and question_id = qs;

  assert not fn_question_is_locked(qs), 'nothing is locked before an attempt';
  assert fn_test_registered_count(t1) = 0;
  assert (select count(*) from attempts) = 0;
end $$;

\echo '=== 6.2 marking and the paper: resolved marks, and the answer key never leaves'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  t1 uuid := '00000000-0000-7000-8000-000000000f01';
  sec1 uuid := '00000000-0000-7000-8000-000000000f21';
  qs uuid := '00000000-0000-7000-8000-000000000f31'; qm uuid := '00000000-0000-7000-8000-000000000f32';
  qn uuid := '00000000-0000-7000-8000-000000000f33'; qp uuid := '00000000-0000-7000-8000-000000000f34';
  r record; secret text; cols text[];
begin
  perform set_config('app.tenant_id', ta::text, true);

  -- order: section, then the order inside it
  assert (select array_agg(question_id order by section_order, display_order) from fn_attempts_marking(ta,t1)) = array[qs,qm,qn,qp];
  -- the override on the test question wins; the section rule is next; the question's own default is last
  select * into r from fn_attempts_marking(ta,t1) where question_id = qs;
  assert r.marks_correct = 5 and r.marks_negative = 1 and r.partial_per_option is null, r::text;
  select * into r from fn_attempts_marking(ta,t1) where question_id = qm;
  assert r.marks_correct = 4 and r.marks_negative = 2 and r.partial_per_option = 1, r::text;
  select * into r from fn_attempts_marking(ta,t1) where question_id = qn;
  assert r.marks_correct = 4 and r.marks_negative = 0 and r.partial_per_option is null, r::text;
  select * into r from fn_attempts_marking(ta,t1) where question_id = qp;
  assert r.marks_correct = 3 and r.marks_negative = 1, 'no rule for passage questions, so the question default: ' || r::text;
  assert (select count(*) from fn_attempts_marking(tb,t1)) = 0, 'another institute gets nothing';

  -- the paper
  assert (select count(*) from fn_attempts_paper(ta,t1)) = 4;
  select * into r from fn_attempts_paper(ta,t1) where question_id = qs;
  assert r.type = 'single' and r.stem_html = '<p>Which one?</p>' and jsonb_array_length(r.options) = 4 and r.section_name = 'Physics', r::text;
  assert r.options->0->>'key' = 'A' and r.options->0->>'html' = '<p>one</p>' and r.options->3->>'key' = 'D', r.options::text;
  assert r.marks_correct = 5 and r.marks_negative = 1;
  select * into r from fn_attempts_paper(ta,t1) where question_id = qn;
  assert jsonb_array_length(r.options) = 0, 'a numerical question has no options';
  select * into r from fn_attempts_paper(ta,t1) where question_id = qp;
  assert r.passage_title = 'The passage' and r.passage_html = '<p>Read this first</p>' and r.passage_id is not null, r::text;
  assert r.figure_url = 'https://example.in/fig.png' and r.figure_alt = 'A figure', r::text;
  assert (select count(*) from fn_attempts_paper(tb,t1)) = 0, 'another institute gets nothing';

  -- THE ANSWER KEY: no column carries it, and none of the text does either
  select proargnames into cols from pg_proc where proname = 'fn_attempts_paper';
  assert not (cols && array['is_correct','correct','solution_html','solution','numeric_answer','numeric_tolerance','answer','answers']), cols::text;
  select string_agg(p::text, ' ') into secret from fn_attempts_paper(ta,t1) p;
  assert secret not like '%SECRET-SOLUTION%' and secret not like '%12345%' and secret not like '%correct%' and secret not like '%is_correct%', 'the paper leaks the key';
  for r in select options from fn_attempts_paper(ta,t1) loop
    assert not exists (select 1 from jsonb_array_elements(r.options) o where (select array_agg(k order by k) from jsonb_object_keys(o) k) <> array['html','key']), 'an option carries more than key and html';
  end loop;
end $$;

\echo '=== 6.3 the brief and the sections'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  s1 uuid := '00000000-0000-7000-8000-000000000f11';
  t1 uuid := '00000000-0000-7000-8000-000000000f01';
  r record; opens timestamptz;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select opens_at into opens from tests where id = t1;

  select * into r from fn_attempts_brief(ta,t1,s1,opens - interval '1 minute');
  assert r.name = 'Attempts test one' and r.status = 'scheduled' and r.series_label = 'JEE Main' and r.duration_minutes = 60, r::text;
  assert r.total_questions = 4 and r.total_marks = 15 and r.timing_mode = 'overall' and r.languages = array['en','hi'], r::text;
  assert r.warn_on_tab_switch and r.tab_switch_limit = 3 and r.max_attempts = 2, r::text;
  assert r.window_state = 'not_open' and r.attempts_used = 0 and r.running_attempt_id is null and r.last_attempt_id is null, r::text;
  assert (select window_state from fn_attempts_brief(ta,t1,s1,opens)) = 'open', 'open at the opening minute';
  assert (select window_state from fn_attempts_brief(ta,t1,s1,opens + interval '6 hours')) = 'closed', 'closed at the closing minute';
  assert (select count(*) from fn_attempts_brief(ta,gen_random_uuid(),s1,opens)) = 0;
  assert (select count(*) from fn_attempts_brief(tb,t1,s1,opens)) = 0, 'another institute gets nothing';

  assert (select count(*) from fn_attempts_brief_sections(ta,t1)) = 2;
  assert (select array_agg(question_count order by display_order) from fn_attempts_brief_sections(ta,t1)) = array[2,2];
  assert (select name from fn_attempts_brief_sections(ta,t1) where display_order = 2) = 'Mixed';
  assert (select count(*) from fn_attempts_brief_sections(tb,t1)) = 0;
end $$;

\echo '=== 6.4 start: window, language, one running attempt, resume, expiry, the real answer-key lock'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000f11'; s2 uuid := '00000000-0000-7000-8000-000000000f12';
  t1 uuid := '00000000-0000-7000-8000-000000000f01';
  qs uuid := '00000000-0000-7000-8000-000000000f31'; qx uuid := '00000000-0000-7000-8000-000000000f35';
  r record; a record; opens timestamptz; t0 timestamptz; first_id uuid; failed boolean;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select opens_at into opens from tests where id = t1;
  t0 := opens + interval '10 minutes';

  assert (select code from fn_attempts_start(ta,gen_random_uuid(),s1,'en',t0)) = 'not_found';
  assert (select code from fn_attempts_start(tb,t1,s1,'en',t0)) = 'not_found', 'another institute cannot start it';
  assert (select code from fn_attempts_start(ta,t1,s1,'en',opens - interval '1 second')) = 'not_open';
  assert (select code from fn_attempts_start(ta,t1,s1,'en',opens + interval '6 hours')) = 'closed';
  assert (select code from fn_attempts_start(ta,t1,s1,'fr',t0)) = 'language', 'the test is not offered in French';
  assert (select count(*) from attempts) = 0, 'refusals leave nothing behind';

  select * into r from fn_attempts_start(ta,t1,s1,'hi',t0);
  assert r.code = 'ok' and r.attempt_id is not null, r::text;
  assert r.deadline_at = t0 + interval '60 minutes' and r.grace_seconds = 10, 'start reports the deadline and the grace: ' || r::text;
  first_id := r.attempt_id;
  select * into a from attempts where id = first_id;
  assert a.attempt_no = 1 and a.status = 'in_progress' and a.language = 'hi' and a.started_at = t0, a::text;
  assert a.deadline_at = t0 + interval '60 minutes' and a.submitted_at is null and a.tab_switch_count = 0 and a.paper_seed is not null, a::text;
  assert a.student_id = s1 and a.tenant_id = ta and a.test_id = t1;
  assert (select count(*) from attempt_events where attempt_id = first_id and kind = 'started') = 1;

  -- a second tap resumes the same attempt
  select * into r from fn_attempts_start(ta,t1,s1,'en',t0 + interval '2 minutes');
  assert r.code = 'resumed' and r.attempt_id = first_id and r.deadline_at = t0 + interval '60 minutes', r::text;
  assert (select language from attempts where id = first_id) = 'hi', 'the language chosen first stays';
  assert (select count(*) from attempts where test_id = t1 and student_id = s1) = 1;
  assert (select count(*) from attempt_events where attempt_id = first_id and kind = 'resumed') = 1;
  -- the unique index is the backstop for two starts that race
  failed := false;
  begin
    insert into attempts (tenant_id, test_id, student_id, attempt_no, started_at, deadline_at, paper_seed)
    values (ta, t1, s1, 2, t0, t0 + interval '1 hour', 1);
  exception when unique_violation then failed := true; end;
  assert failed, 'two running attempts for one student and test were accepted';
  -- the seed makes the same paper come back, and two attempts get different papers
  select * into r from fn_attempts_start(ta,t1,s2,'en',t0);
  assert r.code = 'ok';
  assert (select paper_seed from attempts where id = first_id) <> (select paper_seed from attempts where id = r.attempt_id), 'two attempts got the same seed';

  -- after the deadline the running attempt is reported, not resumed
  select * into r from fn_attempts_start(ta,t1,s1,'en',t0 + interval '61 minutes');
  assert r.code = 'running_expired' and r.attempt_id = first_id, r::text;

  -- the answer-key lock is real now
  assert fn_question_is_locked(qs), 'a question on a test with an attempt is locked';
  assert not fn_question_is_locked(qx), 'a question on no test is not';
  assert fn_test_registered_count(t1) = 2, 'two students have started it';
  failed := false;
  begin update questions set default_marks = 9 where id = qs; exception when sqlstate 'PK010' then failed := true; end;
  assert failed, 'the key of a locked question changed';
  failed := false;
  begin update question_options set is_correct = not is_correct where question_id = qs and option_key = 'A'; exception when sqlstate 'PK010' then failed := true; end;
  assert failed, 'a correct option of a locked question changed';
  -- an unlocked question still changes
  update questions set default_marks = 5 where id = qx;
  assert (select default_marks from questions where id = qx) = 5;
  -- other institutes see none of it
  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from attempts) = 0 and (select count(*) from attempt_answers) = 0 and (select count(*) from attempt_events) = 0, 'row-level security';
end $$;

\echo '=== 6.5 get and answers'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  s1 uuid := '00000000-0000-7000-8000-000000000f11'; s2 uuid := '00000000-0000-7000-8000-000000000f12';
  t1 uuid := '00000000-0000-7000-8000-000000000f01';
  r record; id1 uuid;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select id into id1 from attempts where test_id = t1 and student_id = s1;

  select * into r from fn_attempts_get(ta,id1,s1);
  assert r.test_id = t1 and r.student_id = s1 and r.test_name = 'Attempts test one' and r.series_label = 'JEE Main', r::text;
  assert r.status = 'in_progress' and r.language = 'hi' and r.duration_minutes = 60 and r.timing_mode = 'overall', r::text;
  assert r.shuffle_questions and r.shuffle_options and r.warn_on_tab_switch and r.tab_switch_limit = 3 and r.submit_grace_seconds = 10, r::text;
  assert r.attempt_no = 1 and r.tab_switch_count = 0 and r.paper_seed is not null, r::text;
  assert (select count(*) from fn_attempts_get(ta,id1,s2)) = 0, 'a student cannot read another student''s attempt';
  assert (select count(*) from fn_attempts_get(ta,id1,null)) = 1, 'the system can';
  assert (select count(*) from fn_attempts_get(tb,id1,s1)) = 0, 'another institute cannot';
  assert (select count(*) from fn_attempts_get(ta,gen_random_uuid(),s1)) = 0;
  assert (select count(*) from fn_attempts_answers(ta,id1)) = 0;
end $$;

\echo '=== 6.6 save: upsert, seq, time, tab switches, unknown question, the clock and the grace'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  s1 uuid := '00000000-0000-7000-8000-000000000f11'; s2 uuid := '00000000-0000-7000-8000-000000000f12';
  t1 uuid := '00000000-0000-7000-8000-000000000f01';
  qs uuid := '00000000-0000-7000-8000-000000000f31'; qm uuid := '00000000-0000-7000-8000-000000000f32';
  qn uuid := '00000000-0000-7000-8000-000000000f33'; qx uuid := '00000000-0000-7000-8000-000000000f35';
  id1 uuid; t0 timestamptz; r record; failed boolean;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select id, started_at into id1, t0 from attempts where test_id = t1 and student_id = s1;

  -- first save: two answers
  select * into r from fn_attempts_save_answers(ta,id1,s1,jsonb_build_array(
    jsonb_build_object('questionId',qs,'selectedKeys',jsonb_build_array('B'),'numericText','','status','answered','timeSpentSeconds',20,'seq',1),
    jsonb_build_object('questionId',qn,'selectedKeys',jsonb_build_array(),'numericText','12345.5','status','answered','timeSpentSeconds',40,'seq',1)),
    0, t0 + interval '5 minutes');
  assert r.code = 'ok' and r.saved_at = t0 + interval '5 minutes', r::text;
  assert (select last_saved_at from attempts where id = id1) = t0 + interval '5 minutes';
  assert (select count(*) from fn_attempts_answers(ta,id1)) = 2;
  select * into r from fn_attempts_answers(ta,id1) where question_id = qn;
  assert r.numeric_text = '12345.5' and r.status = 'answered' and r.time_spent_seconds = 40 and cardinality(r.selected_keys) = 0, r::text;
  select * into r from fn_attempts_answers(ta,id1) where question_id = qs;
  assert r.selected_keys = array['B'], r::text;

  -- an empty save is fine (only the tab count)
  assert (select code from fn_attempts_save_answers(ta,id1,s1,'[]',0,t0 + interval '6 minutes')) = 'ok';
  assert (select code from fn_attempts_save_answers(ta,id1,s1,null,0,t0 + interval '6 minutes')) = 'ok';

  -- a newer save wins; a stale one (lower seq, arriving late) is dropped
  perform fn_attempts_save_answers(ta,id1,s1,jsonb_build_array(jsonb_build_object('questionId',qs,'selectedKeys',jsonb_build_array('C'),'status','answered','timeSpentSeconds',25,'seq',5)),0,t0 + interval '7 minutes');
  assert (select selected_keys from fn_attempts_answers(ta,id1) where question_id = qs) = array['C'];
  perform fn_attempts_save_answers(ta,id1,s1,jsonb_build_array(jsonb_build_object('questionId',qs,'selectedKeys',jsonb_build_array('A'),'status','answered','timeSpentSeconds',22,'seq',3)),0,t0 + interval '7 minutes');
  assert (select selected_keys from fn_attempts_answers(ta,id1) where question_id = qs) = array['C'], 'a stale save undid a newer one';
  assert (select time_spent_seconds from fn_attempts_answers(ta,id1) where question_id = qs) = 25, 'time only grows';
  -- no seq at all: last write wins
  perform fn_attempts_save_answers(ta,id1,s1,jsonb_build_array(jsonb_build_object('questionId',qs,'selectedKeys',jsonb_build_array('D'),'status','answered-marked','timeSpentSeconds',30)),0,t0 + interval '8 minutes');
  select * into r from fn_attempts_answers(ta,id1) where question_id = qs;
  assert r.selected_keys = array['D'] and r.status = 'answered-marked' and r.time_spent_seconds = 30, r::text;
  -- a clear: nothing selected any more
  perform fn_attempts_save_answers(ta,id1,s1,jsonb_build_array(jsonb_build_object('questionId',qs,'selectedKeys',jsonb_build_array(),'status','not-answered','timeSpentSeconds',31)),0,t0 + interval '8 minutes');
  select * into r from fn_attempts_answers(ta,id1) where question_id = qs;
  assert cardinality(r.selected_keys) = 0 and r.status = 'not-answered', r::text;

  -- the same question twice in one request: the later one counts
  perform fn_attempts_save_answers(ta,id1,s1,jsonb_build_array(
    jsonb_build_object('questionId',qm,'selectedKeys',jsonb_build_array('A'),'status','answered','timeSpentSeconds',5),
    jsonb_build_object('questionId',qm,'selectedKeys',jsonb_build_array('A','C'),'status','answered','timeSpentSeconds',9)),0,t0 + interval '9 minutes');
  assert (select selected_keys from fn_attempts_answers(ta,id1) where question_id = qm) = array['A','C'];
  assert (select count(*) from fn_attempts_answers(ta,id1)) = 3;

  -- tab switches only go up, and a rise is logged once
  perform fn_attempts_save_answers(ta,id1,s1,'[]',2,t0 + interval '10 minutes');
  perform fn_attempts_save_answers(ta,id1,s1,'[]',1,t0 + interval '11 minutes');
  assert (select tab_switch_count from attempts where id = id1) = 2;
  assert (select count(*) from attempt_events where attempt_id = id1 and kind = 'tab_switch') = 1;
  assert (select detail->>'to' from attempt_events where attempt_id = id1 and kind = 'tab_switch') = '2';

  -- an unknown question refuses the whole request and writes nothing
  select * into r from fn_attempts_save_answers(ta,id1,s1,jsonb_build_array(
    jsonb_build_object('questionId',qn,'numericText','1','status','answered','timeSpentSeconds',99),
    jsonb_build_object('questionId',qx,'selectedKeys',jsonb_build_array('A'),'status','answered','timeSpentSeconds',1)),
    5, t0 + interval '12 minutes');
  assert r.code = 'unknown_question' and r.saved_at is null, r::text;
  assert (select numeric_text from fn_attempts_answers(ta,id1) where question_id = qn) = '12345.5', 'a refused save still wrote';
  assert (select tab_switch_count from attempts where id = id1) = 2, 'a refused save still moved the tab count';

  -- somebody else's attempt, another institute, a missing attempt
  assert (select code from fn_attempts_save_answers(ta,id1,s2,'[]',0,t0)) = 'not_found';
  assert (select code from fn_attempts_save_answers(tb,id1,s1,'[]',0,t0)) = 'not_found';
  assert (select code from fn_attempts_save_answers(ta,gen_random_uuid(),s1,'[]',0,t0)) = 'not_found';

  -- the database refuses what the service would already have refused
  failed := false;
  begin perform fn_attempts_save_answers(ta,id1,s1,jsonb_build_array(jsonb_build_object('questionId',qs,'status','weird')),0,t0 + interval '13 minutes'); exception when check_violation then failed := true; end;
  assert failed, 'an unknown palette status was accepted';
  failed := false;
  begin perform fn_attempts_save_answers(ta,id1,s1,jsonb_build_array(jsonb_build_object('questionId',qs,'selectedKeys',jsonb_build_array('Z'),'status','answered')),0,t0 + interval '13 minutes'); exception when check_violation then failed := true; end;
  assert failed, 'option key Z was accepted';
  failed := false;
  begin perform fn_attempts_save_answers(ta,id1,s1,jsonb_build_array(jsonb_build_object('questionId',qn,'numericText',repeat('9',41),'status','answered')),0,t0 + interval '13 minutes'); exception when check_violation then failed := true; end;
  assert failed, 'a 41-character numeric answer was accepted';

  -- the clock: saves are taken until the deadline plus the 10 second grace
  assert (select code from fn_attempts_save_answers(ta,id1,s1,'[]',0,t0 + interval '60 minutes 10 seconds')) = 'ok', 'inside the grace';
  assert (select code from fn_attempts_save_answers(ta,id1,s1,'[]',0,t0 + interval '60 minutes 11 seconds')) = 'ended', 'past the grace';
  assert (select status from attempts where id = id1) = 'in_progress', 'save only reports; the service submits';
end $$;

\echo '=== 6.7 submit: final answers, idempotent, the answers freeze, attempts used, the grace'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  s1 uuid := '00000000-0000-7000-8000-000000000f11'; s2 uuid := '00000000-0000-7000-8000-000000000f12';
  t1 uuid := '00000000-0000-7000-8000-000000000f01';
  qs uuid := '00000000-0000-7000-8000-000000000f31'; qn uuid := '00000000-0000-7000-8000-000000000f33';
  id1 uuid; id2 uuid; id3 uuid; t0 timestamptz; r record; failed boolean;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select id, started_at into id1, t0 from attempts where test_id = t1 and student_id = s1 and attempt_no = 1;

  -- the student submits, with the last answers
  select * into r from fn_attempts_submit(ta,id1,s1,jsonb_build_array(
    jsonb_build_object('questionId',qs,'selectedKeys',jsonb_build_array('B'),'status','answered','timeSpentSeconds',50,'seq',9)),
    2,'student',t0 + interval '20 minutes');
  assert r.code = 'ok' and r.newly_submitted and r.submitted_at = t0 + interval '20 minutes' and r.test_id = t1 and r.student_id = s1, r::text;
  select * into r from attempts where id = id1;
  assert r.status = 'submitted' and r.submit_reason = 'student' and r.submitted_at = t0 + interval '20 minutes' and r.tab_switch_count = 2, r::text;
  assert (select selected_keys from fn_attempts_answers(ta,id1) where question_id = qs) = array['B'], 'the final answers were not kept';
  assert (select count(*) from attempt_events where attempt_id = id1 and kind = 'submitted') = 1;
  assert (select detail->>'reason' from attempt_events where attempt_id = id1 and kind = 'submitted') = 'student';

  -- again, with other answers: nothing changes, and it says so
  select * into r from fn_attempts_submit(ta,id1,s1,jsonb_build_array(
    jsonb_build_object('questionId',qs,'selectedKeys',jsonb_build_array('A'),'status','answered','timeSpentSeconds',99)),
    7,'timeout',t0 + interval '25 minutes');
  assert r.code = 'ok' and not r.newly_submitted and r.submitted_at = t0 + interval '20 minutes', r::text;
  assert (select selected_keys from fn_attempts_answers(ta,id1) where question_id = qs) = array['B'], 'a second submit changed the answers';
  assert (select submit_reason from attempts where id = id1) = 'student' and (select tab_switch_count from attempts where id = id1) = 2;
  assert (select count(*) from attempt_events where attempt_id = id1 and kind = 'submitted') = 1, 'logged twice';

  -- after the submit: save says so, nobody else can submit it, and the answers are frozen in the database too
  assert (select code from fn_attempts_save_answers(ta,id1,s1,'[]',0,t0 + interval '26 minutes')) = 'submitted';
  assert (select code from fn_attempts_submit(ta,id1,s2,'[]',0,'student',t0 + interval '26 minutes')) = 'not_found';
  assert (select code from fn_attempts_submit(tb,id1,s1,'[]',0,'student',t0 + interval '26 minutes')) = 'not_found';
  assert (select code from fn_attempts_submit(ta,gen_random_uuid(),s1,'[]',0,'student',t0)) = 'not_found';
  failed := false;
  begin update attempt_answers set numeric_text = '1' where attempt_id = id1 and question_id = qs; exception when sqlstate 'PK030' then failed := true; end;
  assert failed, 'the answer of a submitted attempt changed';
  failed := false;
  begin insert into attempt_answers (attempt_id, question_id, tenant_id) values (id1, qn, ta); exception when sqlstate 'PK030' then failed := true; end;
  assert failed, 'an answer was added to a submitted attempt';

  -- the brief now knows about the finished attempt
  select * into r from fn_attempts_brief(ta,t1,s1,t0 + interval '30 minutes');
  assert r.attempts_used = 1 and r.running_attempt_id is null and r.last_attempt_id = id1, r::text;

  -- a second attempt is allowed (max 2), the third is not
  select * into r from fn_attempts_start(ta,t1,s1,'en',t0 + interval '30 minutes');
  assert r.code = 'ok', r::text;
  id2 := r.attempt_id;
  assert (select attempt_no from attempts where id = id2) = 2;
  assert (select running_attempt_id from fn_attempts_brief(ta,t1,s1,t0 + interval '31 minutes')) = id2;
  assert (select code from fn_attempts_submit(ta,id2,s1,'[]',0,'student',t0 + interval '31 minutes')) = 'ok';
  assert (select code from fn_attempts_start(ta,t1,s1,'en',t0 + interval '32 minutes')) = 'limit_reached';
  assert (select count(*) from attempts where test_id = t1 and student_id = s1) = 2;
  assert (select last_attempt_id from fn_attempts_brief(ta,t1,s1,t0 + interval '33 minutes')) = id2, 'the latest attempt is the last one';
  assert fn_test_registered_count(t1) = 2, 'one student sitting twice counts once';

  -- the other student runs out of time. A submit inside the grace keeps the answers; the time is the deadline.
  select id, started_at into id3, t0 from attempts where test_id = t1 and student_id = s2 and attempt_no = 1;
  select * into r from fn_attempts_submit(ta,id3,s2,jsonb_build_array(
    jsonb_build_object('questionId',qn,'numericText','7','status','answered','timeSpentSeconds',5)),
    0,'student',t0 + interval '60 minutes 5 seconds');
  assert r.code = 'ok' and r.newly_submitted and r.submitted_at = t0 + interval '60 minutes', 'never later than the deadline: ' || r::text;
  assert (select submit_reason from attempts where id = id3) = 'timeout', 'a submit after the deadline is a timeout';
  assert (select numeric_text from fn_attempts_answers(ta,id3) where question_id = qn) = '7', 'inside the grace the answers count';

  -- past the grace the answers are ignored, and the attempt is still submitted with what it had
  select * into r from fn_attempts_start(ta,t1,s2,'en',t0 + interval '70 minutes');
  assert r.code = 'ok';
  id3 := r.attempt_id;
  perform fn_attempts_save_answers(ta,id3,s2,jsonb_build_array(jsonb_build_object('questionId',qn,'numericText','3','status','answered','timeSpentSeconds',9)),0,t0 + interval '75 minutes');
  select * into r from fn_attempts_submit(ta,id3,s2,jsonb_build_array(
    jsonb_build_object('questionId',qn,'numericText','4','status','answered','timeSpentSeconds',99)),
    9,'student',t0 + interval '130 minutes 11 seconds');
  assert r.code = 'ok' and r.newly_submitted and r.submitted_at = t0 + interval '130 minutes', r::text;
  assert (select numeric_text from fn_attempts_answers(ta,id3) where question_id = qn) = '3', 'answers after the grace were kept';
  assert (select tab_switch_count from attempts where id = id3) = 0, 'a tab count after the grace was kept';
  assert (select submit_reason from attempts where id = id3) = 'timeout';
end $$;

\echo '=== 6.8 more tests: window end, tab limit, unknown question on submit, empty and draft tests'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid := '00000000-0000-7000-8000-000000000f11'; s2 uuid := '00000000-0000-7000-8000-000000000f12';
  t2 uuid := '00000000-0000-7000-8000-000000000f02'; t3 uuid := '00000000-0000-7000-8000-000000000f03'; t4 uuid := '00000000-0000-7000-8000-000000000f04';
  sec3 uuid := '00000000-0000-7000-8000-000000000f23';
  qs uuid := '00000000-0000-7000-8000-000000000f31'; qn uuid := '00000000-0000-7000-8000-000000000f33'; qx uuid := '00000000-0000-7000-8000-000000000f35';
  opens timestamptz := now() + interval '2 hours'; closes timestamptz; sections jsonb;
  r record; ida uuid; idb uuid; idc uuid;
begin
  perform set_config('app.tenant_id', ta::text, true);
  closes := opens + interval '20 minutes';
  sections := jsonb_build_array(jsonb_build_object('id', sec3, 'name', 'All', 'subject_name', 'Physics', 'display_order', 1, 'question_count', 2,
    'rules', '[]'::jsonb, 'question_ids', jsonb_build_array(qs, qn)));
  -- the window is 20 minutes and the test is 60: the attempt ends with the window
  assert fn_tests_save(ta,u,t2,true,null,'jee-main','Window test','full',60,2,8,'scheduled',opens,closes,true,'free',array['en'],'overall',false,false,true,3,true,false,5,'immediate',sections,null,'approved');
  assert fn_tests_save(ta,u,t3,true,null,'jee-main','Empty test','full',60,0,0,'scheduled',opens,null,false,'free',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null,'approved');
  assert fn_tests_save(ta,u,t4,true,null,'jee-main','Draft test','full',60,0,0,'draft',null,null,false,'free',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null);

  assert (select code from fn_attempts_start(ta,t3,s1,'en',opens + interval '1 minute')) = 'empty';
  assert (select code from fn_attempts_start(ta,t4,s1,'en',opens + interval '1 minute')) = 'not_open', 'a draft test cannot be started';
  assert (select code from fn_attempts_start(ta,t2,s1,'hi',opens + interval '1 minute')) = 'language', 'the test is English only';
  assert (select code from fn_attempts_start(ta,t2,s2,'en',closes)) = 'closed', 'closed at the closing minute';

  select * into r from fn_attempts_start(ta,t2,s1,'en',opens + interval '5 minutes');
  assert r.code = 'ok'; ida := r.attempt_id;
  assert (select deadline_at from attempts where id = ida) = closes, 'the deadline is the end of the window, not start + 60 minutes';
  -- a window that has not been closed by the clock still ends the attempt when it says so
  assert (select code from fn_attempts_save_answers(ta,ida,s1,'[]',0,closes + interval '10 seconds')) = 'ok';
  assert (select code from fn_attempts_save_answers(ta,ida,s1,'[]',0,closes + interval '11 seconds')) = 'ended';

  -- the tab-switch limit is 3: two switches is not enough to claim it
  select * into r from fn_attempts_submit(ta,ida,s1,'[]',2,'tab-limit',opens + interval '8 minutes');
  assert r.code = 'ok' and (select submit_reason from attempts where id = ida) = 'student', 'a tab-limit claim under the limit was believed';
  select * into r from fn_attempts_start(ta,t2,s1,'en',opens + interval '9 minutes');
  assert r.code = 'ok'; idb := r.attempt_id;
  perform fn_attempts_submit(ta,idb,s1,'[]',3,'tab-limit',opens + interval '10 minutes');
  assert (select submit_reason from attempts where id = idb) = 'tab-limit', 'a real tab-limit was not recorded';
  assert (select tab_switch_count from attempts where id = idb) = 3;
  -- with no limit on the test, it can never be the reason
  update tests set tab_switch_limit = 0 where id = t2;
  select * into r from fn_attempts_start(ta,t2,s1,'en',opens + interval '11 minutes');
  assert r.code = 'ok'; idc := r.attempt_id;
  perform fn_attempts_submit(ta,idc,s1,'[]',9,'tab-limit',opens + interval '12 minutes');
  assert (select submit_reason from attempts where id = idc) = 'student', 'tab-limit on a test without a limit';

  -- an unknown question on submit refuses the submit; the attempt carries on
  select * into r from fn_attempts_start(ta,t2,s2,'en',opens + interval '5 minutes');
  assert r.code = 'ok'; ida := r.attempt_id;
  select * into r from fn_attempts_submit(ta,ida,s2,jsonb_build_array(
    jsonb_build_object('questionId',qn,'numericText','1','status','answered'),
    jsonb_build_object('questionId',qx,'selectedKeys',jsonb_build_array('A'),'status','answered')),
    0,'student',opens + interval '6 minutes');
  assert r.code = 'unknown_question' and not r.newly_submitted, r::text;
  assert (select status from attempts where id = ida) = 'in_progress' and (select count(*) from fn_attempts_answers(ta,ida)) = 0, 'a refused submit changed something';
  assert (select count(*) from attempt_events where attempt_id = ida and kind = 'submitted') = 0;
  assert (select code from fn_attempts_submit(ta,ida,s2,'[]',0,'student',opens + interval '7 minutes')) = 'ok';
end $$;

\echo '=== 6.9 the sweep: only attempts past the deadline and the grace, oldest first, any institute'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  s1 uuid := '00000000-0000-7000-8000-000000000f11'; s2 uuid := '00000000-0000-7000-8000-000000000f12';
  t2 uuid := '00000000-0000-7000-8000-000000000f02';
  opens timestamptz; closes timestamptz; ida uuid; idb uuid; r record;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select opens_at, closes_at into opens, closes from tests where id = t2;
  select attempt_id into ida from fn_attempts_start(ta,t2,s1,'en',opens + interval '1 minute');
  select attempt_id into idb from fn_attempts_start(ta,t2,s2,'en',opens + interval '2 minutes');
  assert ida is not null and idb is not null;

  -- the sweep works across institutes, so it runs in platform scope
  perform set_config('app.tenant_id', '', true);
  perform set_config('app.platform', 'on', true);
  assert (select count(*) from fn_attempts_expired(closes + interval '10 seconds', 100)) = 0, 'still inside the grace';
  assert (select count(*) from fn_attempts_expired(closes + interval '11 seconds', 100)) = 2;
  assert (select count(*) from fn_attempts_expired(closes + interval '11 seconds', 1)) = 1, 'the limit';
  assert (select attempt_id from fn_attempts_expired(closes + interval '11 seconds', 1)) in (ida, idb);
  assert (select tenant_id from fn_attempts_expired(closes + interval '11 seconds', 1)) = ta;
  -- without platform scope an institute sees only its own
  perform set_config('app.platform', '', true);
  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from fn_attempts_expired(closes + interval '11 seconds', 100)) = 0;

  -- the sweep submits them as the system
  perform set_config('app.tenant_id', ta::text, true);
  select * into r from fn_attempts_submit(ta,ida,null,'[]',0,'timeout',closes + interval '11 seconds');
  assert r.code = 'ok' and r.newly_submitted and r.submitted_at = closes and r.student_id = s1, r::text;
  assert (select submit_reason from attempts where id = ida) = 'timeout';
  assert (select detail->>'by' from attempt_events where attempt_id = ida and kind = 'submitted') = 'system';
  perform set_config('app.tenant_id', '', true);
  perform set_config('app.platform', 'on', true);
  assert (select count(*) from fn_attempts_expired(closes + interval '11 seconds', 100)) = 1, 'one left';
  assert (select attempt_id from fn_attempts_expired(closes + interval '11 seconds', 100)) = idb;
end $$;

\echo '=== 6.10 privileges: attempts are never deleted, the log is never changed'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  t1 uuid := '00000000-0000-7000-8000-000000000f01';
  failed boolean;
begin
  perform set_config('app.tenant_id', ta::text, true);
  failed := false;
  begin delete from attempts; exception when insufficient_privilege then failed := true; end;
  assert failed, 'attempts can be deleted';
  failed := false;
  begin delete from attempt_answers; exception when insufficient_privilege then failed := true; end;
  assert failed, 'attempt answers can be deleted';
  failed := false;
  begin update attempt_events set kind = 'started'; exception when insufficient_privilege then failed := true; end;
  assert failed, 'the event log can be changed';
  failed := false;
  begin delete from attempt_events; exception when insufficient_privilege then failed := true; end;
  assert failed, 'the event log can be deleted';
  failed := false;
  begin create table sneaky (id int); exception when insufficient_privilege then failed := true; end;
  assert failed, 'DDL was allowed';

  assert (select count(*) from attempts) > 0;
  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from attempts) = 0 and (select count(*) from attempt_answers) = 0, 'another institute sees attempts';
end $$;
\echo 'ATTEMPTS OK'

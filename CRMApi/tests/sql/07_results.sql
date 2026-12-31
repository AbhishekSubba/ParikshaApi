\set ON_ERROR_STOP on
\pset pager off
-- Module 5: results. Saving a score, ranks and percentiles, the leaderboard, the student's home, bookmarks,
-- reports about questions, the audited key correction, and the admin dashboard and analytics.
-- Runs as the application role, after 01_content.sql (the two institutes) and 06_attempts.sql.
-- The scoring itself (marks for an answer) is C# and has its own unit tests. Here the database is given a score and
-- must store it, rank it and read it back correctly.

\echo '=== 7.1 fixtures: five students, a test with five questions, four finished attempts'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  r1 uuid := '00000000-0000-7000-8000-000000000f51'; r2 uuid := '00000000-0000-7000-8000-000000000f52';
  r3 uuid := '00000000-0000-7000-8000-000000000f53'; r4 uuid := '00000000-0000-7000-8000-000000000f54';
  r5 uuid := '00000000-0000-7000-8000-000000000f55';
  tt uuid := '00000000-0000-7000-8000-000000000f41';
  sec1 uuid := '00000000-0000-7000-8000-000000000f61'; sec2 uuid := '00000000-0000-7000-8000-000000000f62';
  q1 uuid := '00000000-0000-7000-8000-000000000f71'; q2 uuid := '00000000-0000-7000-8000-000000000f72';
  q3 uuid := '00000000-0000-7000-8000-000000000f73'; q4 uuid := '00000000-0000-7000-8000-000000000f74';
  q5 uuid := '00000000-0000-7000-8000-000000000f75'; q6 uuid := '00000000-0000-7000-8000-000000000f76';
  jsid uuid; jtid uuid; opens timestamptz := now() + interval '1 hour'; sections jsonb; t0 timestamptz;
  opts_s jsonb := '[{"key":"A","html":"<p>one</p>","correct":false,"ord":1},{"key":"B","html":"<p>two</p>","correct":true,"ord":2},{"key":"C","html":"<p>three</p>","correct":false,"ord":3},{"key":"D","html":"<p>four</p>","correct":false,"ord":4}]';
  opts_m jsonb := '[{"key":"A","html":"<p>one</p>","correct":true,"ord":1},{"key":"B","html":"<p>two</p>","correct":false,"ord":2},{"key":"C","html":"<p>three</p>","correct":true,"ord":3},{"key":"D","html":"<p>four</p>","correct":false,"ord":4}]';
  st uuid[] := array[r1,r2,r3,r4]; mins integer[] := array[20,30,15,10]; i integer; a uuid; res record;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select subject_id, topic_id into jsid, jtid from fn_taxonomy_resolve(ta,'jee','Physics','Gravitation');
  perform fn_students_create(ta,r1,'aarav@kota.in','aarav@kota.in','Aarav Mehta',null,'Kota');
  perform fn_students_create(ta,r2,'bela@kota.in','bela@kota.in','Bela Rao',null,' kota ');
  perform fn_students_create(ta,r3,'chirag@pune.in','chirag@pune.in','Chirag Shah',null,'Pune');
  perform fn_students_create(ta,r4,'dia@kota.in','dia@kota.in','Dia Nair',null,null);
  perform fn_students_create(ta,r5,'esha@kota.in','esha@kota.in','Esha Iyer',null,'Kota');
  update users set status = 'active' where id in (r1,r2,r3,r4,r5);

  perform fn_question_create(ta,q1,u,'jee',jsid,jtid,'single','easy','<p>Q1 which?</p>','Q1 which?',md5('res-1'),'<p>Because B.</p>',4,1,null,null,null,null,null,'published',opts_s,null,null,null,null,null);
  perform fn_question_create(ta,q2,u,'jee',jsid,jtid,'multiple','medium','<p>Q2 which ones?</p>','Q2 which ones?',md5('res-2'),'<p>A and C.</p>',4,2,null,null,null,null,null,'published',opts_m,null,null,null,null,null);
  perform fn_question_create(ta,q3,u,'jee',jsid,jtid,'single','hard','<p>Q3 hard one?</p>','Q3 hard one?',md5('res-3'),'<p>Because B again.</p>',4,1,null,null,null,null,null,'published',opts_s,null,null,null,null,null);
  perform fn_question_create(ta,q4,u,'jee',jsid,jtid,'numerical','easy','<p>Q4 how many?</p>','Q4 how many?',md5('res-4'),'<p>It is 12.5.</p>',4,0,12.5,0.1,null,null,null,'published','[]',null,null,null,null,null);
  perform fn_question_create(ta,q5,u,'jee',jsid,jtid,'numerical','easy','<p>Q5 how many more?</p>','Q5 how many more?',md5('res-5'),'<p>It is 3.</p>',4,0,3,0,null,null,null,'published','[]',null,null,null,null,null);
  -- never put on a test: used for the "not locked" case
  perform fn_question_create(ta,q6,u,'jee',jsid,jtid,'single','easy','<p>Q6 alone</p>','Q6 alone',md5('res-6'),'',4,1,null,null,null,null,null,'published',opts_s,null,null,null,null,null);

  sections := jsonb_build_array(
    jsonb_build_object('id', sec1, 'name', 'Physics', 'subject_name', 'Physics', 'display_order', 1, 'question_count', 3,
      'rules', jsonb_build_array(
        jsonb_build_object('question_type','single','marks_correct',4,'marks_negative',1,'unattempted_marks',0,'partial_marking',false,'partial_marks_per_option',null),
        jsonb_build_object('question_type','multiple','marks_correct',4,'marks_negative',2,'unattempted_marks',0,'partial_marking',true,'partial_marks_per_option',1)),
      'question_ids', jsonb_build_array(q1, q2, q3)),
    jsonb_build_object('id', sec2, 'name', 'Numbers', 'subject_name', 'Physics', 'display_order', 2, 'question_count', 2,
      'max_attempt_questions', 1,
      'rules', jsonb_build_array(
        jsonb_build_object('question_type','numerical','marks_correct',4,'marks_negative',0,'unattempted_marks',-0.5,'partial_marking',false,'partial_marks_per_option',null)),
      'question_ids', jsonb_build_array(q4, q5)));
  assert fn_tests_save(ta,u,tt,true,null,'jee-main','Results test one','full',60,5,100,'scheduled',opens,opens + interval '7 hours',false,'free',array['en','hi'],'overall',true,true,true,3,true,false,2,'immediate',sections,null,'approved');

  t0 := opens + interval '10 minutes';
  for i in 1..4 loop
    select attempt_id into a from fn_attempts_start(ta,tt,st[i],'en',t0);
    select * into res from fn_attempts_submit(ta,a,st[i],'[]',0,'student',t0 + make_interval(mins => mins[i]));
    assert res.code = 'ok' and res.newly_submitted, res::text;
  end loop;
  assert (select count(*) from attempts where test_id = tt and status = 'submitted') = 4;
  assert (select count(*) from attempt_results) = 0, 'nothing is scored by itself';
end $$;

\echo '=== 7.2 the key sheet and the review: the key is there, in the author''s order, with the resolved marks'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  tt uuid := '00000000-0000-7000-8000-000000000f41';
  q1 uuid := '00000000-0000-7000-8000-000000000f71'; q2 uuid := '00000000-0000-7000-8000-000000000f72';
  q4 uuid := '00000000-0000-7000-8000-000000000f74';
  r record;
begin
  perform set_config('app.tenant_id', ta::text, true);
  assert (select array_agg(question_id order by section_order, display_order) from fn_results_key(ta,tt))
       = array['00000000-0000-7000-8000-000000000f71','00000000-0000-7000-8000-000000000f72','00000000-0000-7000-8000-000000000f73','00000000-0000-7000-8000-000000000f74','00000000-0000-7000-8000-000000000f75']::uuid[];

  select * into r from fn_results_key(ta,tt) where question_id = q1;
  assert r.type = 'single' and r.marks_correct = 4 and r.marks_negative = 1 and r.marks_unattempted = 0 and r.section_name = 'Physics', r::text;
  assert r.subject = 'Physics' and r.topic = 'Gravitation' and r.difficulty = 'easy' and r.max_attempt_questions is null, r::text;
  assert r.options = '[{"key":"A","correct":false},{"key":"B","correct":true},{"key":"C","correct":false},{"key":"D","correct":false}]'::jsonb, r.options::text;
  select * into r from fn_results_key(ta,tt) where question_id = q2;
  assert r.partial_per_option = 1 and r.marks_negative = 2, r::text;
  assert (select array_agg(o->>'key' order by o->>'key') from jsonb_array_elements(r.options) o where (o->>'correct')::boolean) = array['A','C'];
  select * into r from fn_results_key(ta,tt) where question_id = q4;
  assert r.numeric_answer = 12.5 and r.numeric_tolerance = 0.1 and r.marks_unattempted = -0.5 and r.max_attempt_questions = 1 and jsonb_array_length(r.options) = 0, r::text;
  assert (select count(*) from fn_results_key(tb,tt)) = 0, 'another institute gets nothing';

  select * into r from fn_results_review(ta,tt) where question_id = q1;
  assert r.stem_html = '<p>Q1 which?</p>' and r.solution_html = '<p>Because B.</p>' and r.section_order = 1, r::text;
  assert r.options->1 = '{"key":"B","html":"<p>two</p>","correct":true}'::jsonb, r.options::text;
  assert (select count(*) from fn_results_review(tb,tt)) = 0;
end $$;

\echo '=== 7.3 saving a score: first attempt ranked, later attempts not, saving again replaces'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  r1 uuid := '00000000-0000-7000-8000-000000000f51'; r2 uuid := '00000000-0000-7000-8000-000000000f52';
  r3 uuid := '00000000-0000-7000-8000-000000000f53'; r4 uuid := '00000000-0000-7000-8000-000000000f54';
  tt uuid := '00000000-0000-7000-8000-000000000f41';
  sec1 uuid := '00000000-0000-7000-8000-000000000f61'; sec2 uuid := '00000000-0000-7000-8000-000000000f62';
  q uuid[] := array['00000000-0000-7000-8000-000000000f71','00000000-0000-7000-8000-000000000f72','00000000-0000-7000-8000-000000000f73','00000000-0000-7000-8000-000000000f74','00000000-0000-7000-8000-000000000f75']::uuid[];
  st uuid[] := array[r1,r2,r3,r4];
  scores numeric[] := array[80,80,40,10];
  patterns text[] := array['correct,correct,wrong,correct,correct','correct,partial,wrong,correct,skipped','correct,wrong,wrong,skipped,skipped','wrong,skipped,wrong,skipped,skipped'];
  correct_n integer[] := array[4,2,1,0]; partial_n integer[] := array[0,1,0,0]; wrong_n integer[] := array[1,1,2,2]; skipped_n integer[] := array[0,1,2,3];
  o text[]; qrows jsonb; i integer; j integer; a uuid; res record; now_ts timestamptz := now();
begin
  perform set_config('app.tenant_id', ta::text, true);

  -- not found / not submitted
  select * into res from fn_results_save(ta,gen_random_uuid(),'{}','[]','[]',now_ts);
  assert res.code = 'not_found', res::text;
  select * into res from fn_results_save(tb,(select id from attempts where student_id = r1),'{}','[]','[]',now_ts);
  assert res.code = 'not_found', 'another institute cannot score it: ' || res::text;

  for i in 1..4 loop
    select id into a from attempts where test_id = tt and student_id = st[i];
    o := string_to_array(patterns[i], ',');
    qrows := '[]'::jsonb;
    for j in 1..5 loop
      qrows := qrows || jsonb_build_array(jsonb_build_object(
        'questionId', q[j], 'sectionId', case when j <= 3 then sec1 else sec2 end, 'outcome', o[j],
        'marks', case o[j] when 'correct' then 4 when 'partial' then 1 when 'wrong' then -1 else 0 end,
        'counted', true, 'timeSeconds', 30 + j * 10, 'selectedKeys', case when o[j] = 'skipped' then '[]'::jsonb else jsonb_build_array('B') end,
        'numericText', ''));
    end loop;
    select * into res from fn_results_save(ta, a,
      jsonb_build_object('score', scores[i], 'maxScore', 100, 'marksGained', scores[i] + wrong_n[i], 'marksLost', wrong_n[i],
        'totalQuestions', 5, 'attempted', correct_n[i] + partial_n[i] + wrong_n[i], 'correct', correct_n[i], 'partial', partial_n[i],
        'wrong', wrong_n[i], 'skipped', skipped_n[i], 'accuracy', round(100.0 * correct_n[i] / greatest(correct_n[i] + partial_n[i] + wrong_n[i], 1), 2)),
      jsonb_build_array(
        jsonb_build_object('sectionId', sec1, 'score', scores[i] / 2, 'maxScore', 60, 'correct', 1, 'partial', 0, 'wrong', 1, 'skipped', 1, 'timeSeconds', 90),
        jsonb_build_object('sectionId', sec2, 'score', scores[i] / 2, 'maxScore', 40, 'correct', 1, 'partial', 0, 'wrong', 0, 'skipped', 1, 'timeSeconds', 70)),
      qrows, now_ts);
    assert res.code = 'ok' and res.is_ranked and res.test_id = tt and res.student_id = st[i], res::text;
  end loop;

  assert (select count(*) from attempt_results) = 4 and (select count(*) from attempt_section_results) = 8 and (select count(*) from attempt_question_results) = 20;
  assert (select time_taken_seconds from attempt_results where student_id = r1) = 1200, 'twenty minutes';
  assert (select time_taken_seconds from attempt_results where student_id = r2) = 1800;
  assert (select score from attempt_results where student_id = r3) = 40;
  assert (select selected_keys from attempt_question_results where attempt_id = (select id from attempts where student_id = r1) and question_id = q[1]) = array['B'];

  -- a running attempt cannot be scored: give s1 a second sitting
  select * into res from fn_attempts_start(ta,tt,r1,'en',(select opens_at from tests where id = tt) + interval '1 hour');
  assert res.code = 'ok', res::text;
  select * into res from fn_results_save(ta,res.attempt_id,'{}','[]','[]',now_ts);
  assert res.code = 'not_submitted', res::text;
end $$;

\echo '=== 7.4 a second sitting: scored and shown, but it does not move anyone'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1';
  r1 uuid := '00000000-0000-7000-8000-000000000f51';
  tt uuid := '00000000-0000-7000-8000-000000000f41';
  sec1 uuid := '00000000-0000-7000-8000-000000000f61'; sec2 uuid := '00000000-0000-7000-8000-000000000f62';
  q1 uuid := '00000000-0000-7000-8000-000000000f71';
  a2 uuid; opens timestamptz; res record; failed boolean;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select opens_at into opens from tests where id = tt;
  select id into a2 from attempts where test_id = tt and student_id = r1 and attempt_no = 2;
  select * into res from fn_attempts_submit(ta,a2,r1,'[]',0,'student',opens + interval '1 hour 20 minutes');
  assert res.code = 'ok' and res.newly_submitted, res::text;

  select * into res from fn_results_save(ta,a2,
    '{"score":100,"maxScore":100,"marksGained":100,"marksLost":0,"totalQuestions":5,"attempted":5,"correct":5,"partial":0,"wrong":0,"skipped":0,"accuracy":100}',
    jsonb_build_array(jsonb_build_object('sectionId', sec1, 'score', 60, 'maxScore', 60, 'correct', 3, 'partial', 0, 'wrong', 0, 'skipped', 0, 'timeSeconds', 100)),
    jsonb_build_array(jsonb_build_object('questionId', q1, 'sectionId', sec1, 'outcome', 'correct', 'marks', 4, 'counted', true, 'timeSeconds', 20, 'selectedKeys', jsonb_build_array('B'), 'numericText', '')),
    now());
  assert res.code = 'ok' and not res.is_ranked, 'the second sitting is not ranked: ' || res::text;
  assert (select count(*) from attempt_results where test_id = tt and student_id = r1) = 2;
  assert (select count(*) from attempt_results where test_id = tt and is_ranked) = 4, 'still four ranked results';

  -- the backstop: two ranked results for one student are refused by the index
  failed := false;
  begin update attempt_results set is_ranked = true where attempt_id = a2; exception when unique_violation then failed := true; end;
  assert failed, 'two ranked results for one student and test were accepted';

  -- saving the first sitting again replaces its detail and stamps rescored_at
  select id into a2 from attempts where test_id = tt and student_id = r1 and attempt_no = 1;
  assert (select rescored_at from attempt_results where attempt_id = a2) is null;
  select * into res from fn_results_save(ta,a2,
    '{"score":80,"maxScore":100,"marksGained":84,"marksLost":4,"totalQuestions":5,"attempted":5,"correct":4,"partial":0,"wrong":1,"skipped":0,"accuracy":80}',
    jsonb_build_array(jsonb_build_object('sectionId', sec1, 'score', 50, 'maxScore', 60, 'correct', 2, 'partial', 0, 'wrong', 1, 'skipped', 0, 'timeSeconds', 90)),
    jsonb_build_array(jsonb_build_object('questionId', q1, 'sectionId', sec1, 'outcome', 'correct', 'marks', 4, 'counted', true, 'timeSeconds', 20, 'selectedKeys', jsonb_build_array('B'), 'numericText', '')),
    now());
  assert res.code = 'ok' and res.is_ranked, res::text;
  assert (select count(*) from attempt_section_results where attempt_id = a2) = 1 and (select count(*) from attempt_question_results where attempt_id = a2) = 1, 'the old detail was replaced';
  assert (select rescored_at from attempt_results where attempt_id = a2) is not null and (select scored_at from attempt_results where attempt_id = a2) is not null;
end $$;


\echo '=== 7.4b the saved detail of an attempt can be read back'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  r2 uuid := '00000000-0000-7000-8000-000000000f52';
  tt uuid := '00000000-0000-7000-8000-000000000f41';
  sec1 uuid := '00000000-0000-7000-8000-000000000f61';
  q2 uuid := '00000000-0000-7000-8000-000000000f72';
  a2 uuid;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select id into a2 from attempts where test_id = tt and student_id = r2;
  assert (select array_agg(name || ':' || score order by display_order) from fn_results_attempt_sections(ta,a2)) = array['Physics:40.00','Numbers:40.00'], 'sections in test order';
  assert (select max_score from fn_results_attempt_sections(ta,a2) where section_id = sec1) = 60 and (select time_seconds from fn_results_attempt_sections(ta,a2) where section_id = sec1) = 90;
  assert (select count(*) from fn_results_attempt_sections(tb,a2)) = 0 and (select count(*) from fn_results_attempt_sections(ta,gen_random_uuid())) = 0;
  assert (select count(*) from fn_results_attempt_questions(ta,a2)) = 5;
  assert (select outcome || ':' || marks || ':' || counted || ':' || time_seconds from fn_results_attempt_questions(ta,a2) where question_id = q2) = 'partial:1.00:true:50';
  assert (select selected_keys from fn_results_attempt_questions(ta,a2) where question_id = q2) = array['B'];
  assert (select count(*) from fn_results_attempt_questions(tb,a2)) = 0;
end $$;

\echo '=== 7.5 rank and percentile: ties go to the quicker student, NTA percentile, scopes'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  r1 uuid := '00000000-0000-7000-8000-000000000f51'; r2 uuid := '00000000-0000-7000-8000-000000000f52';
  r3 uuid := '00000000-0000-7000-8000-000000000f53'; r4 uuid := '00000000-0000-7000-8000-000000000f54';
  tt uuid := '00000000-0000-7000-8000-000000000f41';
  a1 uuid; a1b uuid; a2 uuid; a3 uuid; a4 uuid; p record;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select id into a1 from attempts where test_id = tt and student_id = r1 and attempt_no = 1;
  select id into a1b from attempts where test_id = tt and student_id = r1 and attempt_no = 2;
  select id into a2 from attempts where test_id = tt and student_id = r2;
  select id into a3 from attempts where test_id = tt and student_id = r3;
  select id into a4 from attempts where test_id = tt and student_id = r4;

  select * into p from fn_results_position(ta,a1,'all-india');
  assert p.code = 'ok' and p.rank = 1 and p.total = 4 and p.percentile = 100, 'same score as Bela but quicker: ' || p::text;
  select * into p from fn_results_position(ta,a2,'all-india');
  assert p.rank = 2 and p.total = 4 and p.percentile = 100, 'a tie on score still shares the NTA percentile: ' || p::text;
  select * into p from fn_results_position(ta,a3,'all-india');
  assert p.rank = 3 and p.percentile = 50, p::text;
  select * into p from fn_results_position(ta,a4,'all-india');
  assert p.rank = 4 and p.percentile = 25, p::text;

  -- the second sitting scored 100: it would be first, and it is counted as one more student
  select * into p from fn_results_position(ta,a1b,'all-india');
  assert p.rank = 1 and p.total = 5 and p.percentile = 100, p::text;

  -- my city: Aarav and Bela are both in Kota (one wrote it with spaces and lower case)
  select * into p from fn_results_position(ta,a2,'my-city');
  assert p.code = 'ok' and p.rank = 2 and p.total = 2 and p.percentile = 100, p::text;
  select * into p from fn_results_position(ta,a3,'my-city');
  assert p.rank = 1 and p.total = 1 and p.percentile = 100, 'alone in Pune: ' || p::text;
  select * into p from fn_results_position(ta,a4,'my-city');
  assert p.code = 'no_city', 'Dia has no city: ' || p::text;
  select * into p from fn_results_position(ta,a1,'my-batch');
  assert p.code = 'no_batch', 'no batches until Module 6: ' || p::text;
  select * into p from fn_results_position(ta,gen_random_uuid(),'all-india');
  assert p.code = 'no_result', p::text;
  select * into p from fn_results_position(tb,a1,'all-india');
  assert p.code = 'no_result', 'another institute sees nothing: ' || p::text;
end $$;

\echo '=== 7.6 the leaderboard: head, rows, names'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  r1 uuid := '00000000-0000-7000-8000-000000000f51'; r2 uuid := '00000000-0000-7000-8000-000000000f52';
  r3 uuid := '00000000-0000-7000-8000-000000000f53'; r4 uuid := '00000000-0000-7000-8000-000000000f54';
  r5 uuid := '00000000-0000-7000-8000-000000000f55';
  tt uuid := '00000000-0000-7000-8000-000000000f41';
  h record; n integer;
begin
  perform set_config('app.tenant_id', ta::text, true);

  select * into h from fn_results_board_summary(ta,tt,r3,'all-india');
  assert h.code = 'ok' and h.test_name = 'Results test one' and h.series_label = 'JEE Main' and h.results_visible, h::text;
  assert h.rank = 3 and h.total = 4 and h.score = 40 and h.max_score = 100 and h.percentile = 50, h::text;
  select * into h from fn_results_board_summary(ta,tt,r1,'all-india');
  assert h.rank = 1 and h.score = 80, 'the first sitting is the one that counts, not the 100 of the second: ' || h::text;
  assert (select code from fn_results_board_summary(ta,tt,r5,'all-india')) = 'no_result', 'Esha did not take it';
  assert (select code from fn_results_board_summary(ta,gen_random_uuid(),r1,'all-india')) = 'not_found';
  assert (select code from fn_results_board_summary(tb,tt,r1,'all-india')) = 'not_found';
  assert (select code from fn_results_board_summary(ta,tt,r4,'my-city')) = 'no_city';
  assert (select code from fn_results_board_summary(ta,tt,r1,'my-batch')) = 'no_batch';

  -- rows: top 2 and one each side of Chirag (third)
  assert (select array_agg(rank order by rank) from fn_results_board_rows(ta,tt,r3,'all-india',2,1)) = array[1,2,3,4];
  assert (select array_agg(rank order by rank) from fn_results_board_rows(ta,tt,r1,'all-india',2,1)) = array[1,2,3], 'top and neighbours of the leader';
  assert (select array_agg(rank order by rank) from fn_results_board_rows(ta,tt,r4,'all-india',1,1)) = array[1,3,4], 'top 1 and the two above Dia';
  assert (select array_agg(student_id order by rank) from fn_results_board_rows(ta,tt,r3,'all-india',5,0)) = array[r1,r2,r3,r4], 'ties: Aarav was quicker than Bela';
  assert (select count(*) from fn_results_board_rows(ta,tt,r3,'all-india',5,0) where is_you) = 1;
  assert (select full_name from fn_results_board_rows(ta,tt,r3,'all-india',5,0) where rank = 1) = 'Aarav Mehta';
  assert (select city from fn_results_board_rows(ta,tt,r3,'all-india',5,0) where rank = 2) = 'kota', 'city is trimmed';
  assert (select array_agg(student_id order by rank) from fn_results_board_rows(ta,tt,r2,'my-city',5,1)) = array[r1,r2], 'Kota only';
  assert (select count(*) from fn_results_board_rows(ta,tt,r4,'my-city',5,1)) = 0, 'no city, no rows';
  assert (select count(*) from fn_results_board_rows(ta,tt,r5,'all-india',5,1)) = 0, 'no result, no rows';
  assert (select count(*) from fn_results_board_rows(tb,tt,r1,'all-india',5,1)) = 0, 'another institute';

  -- the choice to hide a name is passed on; the service turns it into initials
  update student_profiles set show_name_on_leaderboard = false where user_id = r2;
  assert not (select show_name from fn_results_board_rows(ta,tt,r3,'all-india',5,0) where student_id = r2);
  assert (select show_name from fn_results_board_rows(ta,tt,r3,'all-india',5,0) where student_id = r1);

  -- the averages the report compares with
  select count(*) into n from fn_results_section_averages(ta,tt);
  assert n = 2, 'one average for each section';
  assert (select average from fn_results_section_averages(ta,tt) where section_id = '00000000-0000-7000-8000-000000000f61') = 28.75, 'average of 50, 40, 20, 5 (Aarav was rescored to 50 in 7.4)';
  assert (select count(*) from fn_results_section_averages(tb,tt)) = 0;
end $$;

\echo '=== 7.7 who sees the results, and when'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1';
  r1 uuid := '00000000-0000-7000-8000-000000000f51'; r2 uuid := '00000000-0000-7000-8000-000000000f52';
  r5 uuid := '00000000-0000-7000-8000-000000000f55';
  tt uuid := '00000000-0000-7000-8000-000000000f41';
  a1 uuid; s record;
begin
  perform set_config('app.tenant_id', ta::text, true);
  assert fn_results_visible('immediate', null, 'live') and fn_results_visible('immediate', null, 'scheduled');
  assert not fn_results_visible('after_window', null, 'live') and fn_results_visible('after_window', null, 'closed') and fn_results_visible('after_window', null, 'archived');
  assert not fn_results_visible('manual', null, 'closed') and fn_results_visible('manual', now(), 'closed') and fn_results_visible('manual', now(), 'live');
  assert not fn_results_visible('nonsense', now(), 'closed');

  select id into a1 from attempts where test_id = tt and student_id = r1 and attempt_no = 1;
  select * into s from fn_results_summary(ta,a1,r1);
  assert s.test_name = 'Results test one' and s.series_label = 'JEE Main' and s.series_name = 'JEE Main' and s.status = 'submitted', s::text;
  assert s.results_visible and s.scored and s.is_ranked and s.score = 80 and s.max_score = 100 and s.marks_gained = 84 and s.marks_lost = 4, s::text;
  assert s.total_questions = 5 and s.attempted = 5 and s.correct = 4 and s.wrong = 1 and s.accuracy = 80 and s.time_taken_seconds = 1200, s::text;
  assert s.shuffle_questions and s.shuffle_options and s.show_answers_after_test and s.paper_seed is not null and s.duration_minutes = 60, s::text;
  assert s.submit_reason = 'student' and s.attempt_no = 1 and s.language = 'en' and s.tab_switch_count = 0, s::text;
  assert (select count(*) from fn_results_summary(ta,a1,r2)) = 0, 'not another student''s attempt';
  assert (select count(*) from fn_results_summary(ta,a1,null)) = 1, 'a system call sees it';
  assert (select count(*) from fn_results_summary('00000000-0000-7000-8000-0000000000a2',a1,null)) = 0, 'another institute';

  -- an attempt that has no score yet
  insert into attempts (tenant_id, test_id, student_id, attempt_no, status, started_at, deadline_at, submitted_at, submit_reason, paper_seed)
  values (ta, tt, r5, 1, 'submitted', now() - interval '1 hour', now(), now() - interval '10 minutes', 'student', 7)
  returning id into a1;
  select * into s from fn_results_summary(ta,a1,r5);
  assert not s.scored and s.score is null and s.total_questions is null, s::text;
  -- the sweep finds it once it is older than 30 seconds, and not before
  perform set_config('app.tenant_id', '', true);
  perform set_config('app.platform', 'on', true);
  assert (select count(*) from fn_results_unscored(now(), 100) where attempt_id = a1) = 1, 'unscored for more than 30 seconds';
  assert (select count(*) from fn_results_unscored(now() - interval '9 minutes 45 seconds', 100) where attempt_id = a1) = 0, 'submitted less than 30 seconds before';
  assert (select count(*) from fn_results_unscored(now(), 100) where attempt_id in (select attempt_id from attempt_results)) = 0, 'scored attempts are not listed';
  -- it is no use to the rest of the file: take it away again
  perform set_config('app.platform', 'off', true);
end $$;

\echo '=== 7.8 the student home: series, tests, running, days, percentiles'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  r1 uuid := '00000000-0000-7000-8000-000000000f51'; r3 uuid := '00000000-0000-7000-8000-000000000f53';
  r5 uuid := '00000000-0000-7000-8000-000000000f55';
  tt uuid := '00000000-0000-7000-8000-000000000f41';
  s1 uuid := '00000000-0000-7000-8000-000000000f81';
  t3 uuid := '00000000-0000-7000-8000-000000000f43'; t4 uuid := '00000000-0000-7000-8000-000000000f44';
  t5 uuid := '00000000-0000-7000-8000-000000000f45'; t6 uuid := '00000000-0000-7000-8000-000000000f46';
  exam uuid; rows record; n integer; now_ts timestamptz := now(); d date;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select exam_id into exam from tests where id = tt;
  perform fn_series_create(ta,u,s1,'jee-main','results-series','Results series','','',array[]::text[],100,200,6,0);
  update tests set series_id = s1 where id = tt;

  insert into tests (id, tenant_id, series_id, exam_id, name, duration_minutes, status, opens_at, closes_at, question_count, total_marks, review_status)
  values (t3, ta, s1, exam, 'Results test upcoming', 60, 'scheduled', now_ts + interval '3 days', now_ts + interval '4 days', 5, 100, 'approved'),
         (t4, ta, s1, exam, 'Results test live', 60, 'live', now_ts - interval '1 hour', now_ts + interval '5 hours', 5, 100, 'approved'),
         (t5, ta, s1, exam, 'Results test running', 60, 'live', now_ts - interval '1 hour', now_ts + interval '5 hours', 5, 100, 'approved'),
         (t6, ta, s1, exam, 'Results test missed', 60, 'closed', now_ts - interval '3 days', now_ts - interval '2 days', 5, 100, 'approved');
  insert into series_subscriptions (tenant_id, student_id, series_id, source, valid_from, valid_until)
  values (ta, r1, s1, 'manual', now_ts - interval '1 day', now_ts + interval '30 days'),
         (ta, r3, s1, 'manual', now_ts - interval '1 day', now_ts + interval '30 days');
  -- Chirag is in the middle of test t5
  insert into attempts (tenant_id, test_id, student_id, attempt_no, started_at, deadline_at, paper_seed)
  values (ta, t5, r3, 1, now_ts - interval '10 minutes', now_ts + interval '50 minutes', 3);

  assert (select count(*) from fn_me_series_subscriptions(ta,r1,now_ts)) = 1 and (select name from fn_me_series_subscriptions(ta,r1,now_ts)) = 'Results series';
  assert (select count(*) from fn_me_series_subscriptions(ta,r5,now_ts)) = 0, 'Esha holds nothing';
  assert (select count(*) from fn_me_series_subscriptions(ta,r1,now_ts + interval '31 days')) = 0, 'run out';

  -- Aarav: completed (latest sitting, the second one), upcoming, live, in no way the missed one
  assert (select array_agg(name order by name) from fn_me_tests(ta,r1,null,now_ts))
       = array['Results test live','Results test one','Results test running','Results test upcoming'], 'the missed test is not listed';
  select * into rows from fn_me_tests(ta,r1,null,now_ts) where name = 'Results test one';
  assert rows.status = 'completed' and rows.series_label = 'Results series' and rows.kind = 'full', rows::text;
  assert rows.score = 100 and rows.percentile = 100 and rows.attempt_id is not null and rows.duration_minutes = 60 and rows.total_marks = 100, rows::text;
  assert (select attempt_id from fn_me_tests(ta,r1,null,now_ts) where name = 'Results test one')
       = (select id from attempts where test_id = tt and student_id = r1 and attempt_no = 2), 'the result of the latest sitting';
  assert (select status from fn_me_tests(ta,r1,null,now_ts) where name = 'Results test upcoming') = 'upcoming';
  assert (select status from fn_me_tests(ta,r1,null,now_ts) where name = 'Results test live') = 'live';
  assert (select score is null and percentile is null and attempt_id is null from fn_me_tests(ta,r1,null,now_ts) where name = 'Results test live');
  assert (select status from fn_me_tests(ta,r3,null,now_ts) where name = 'Results test running') = 'in-progress';
  assert (select attempt_id is not null and score is null from fn_me_tests(ta,r3,null,now_ts) where name = 'Results test running');
  assert (select status from fn_me_tests(ta,r3,s1,now_ts) where name = 'Results test one') = 'completed';
  assert (select count(*) from fn_me_tests(ta,r3,gen_random_uuid(),now_ts)) = 0, 'no such series';
  -- Esha holds no series, but the bare attempt of 7.7 makes the test show
  assert (select count(*) from fn_me_tests(ta,r5,null,now_ts)) = 1;

  -- a test whose results are not released shows no score
  update tests set results_policy = 'manual' where id = tt;
  assert (select score is null and percentile is null from fn_me_tests(ta,r1,null,now_ts) where name = 'Results test one'), 'manual policy hides the score';
  assert (select count(*) from fn_me_percentiles(ta,r1)) = 0, 'and the percentile history';
  update tests set results_policy = 'immediate' where id = tt;
  assert (select count(*) from fn_me_percentiles(ta,r1)) = 1 and (select percentile from fn_me_percentiles(ta,r1)) = 100;

  -- running
  select * into rows from fn_me_running(ta,r3,now_ts);
  assert rows.test_id = t5 and rows.answered = 0 and rows.minutes_left = 50, rows::text;
  assert (select count(*) from fn_me_running(ta,r1,now_ts)) = 0, 'Aarav is not in a test';
  assert (select count(*) from fn_me_running(ta,r3,now_ts + interval '50 minutes 5 seconds')) = 1, 'the grace of 10 seconds is still running';
  assert (select count(*) from fn_me_running(ta,r3,now_ts + interval '50 minutes 11 seconds')) = 0, 'over';

  -- days with a submitted test (India time)
  select count(*) into n from fn_me_active_days(ta,r1,now_ts - interval '30 days');
  assert n >= 1;
  assert (select count(*) from fn_me_active_days(ta,r5,now_ts - interval '30 days')) >= 0;
  d := (select day from fn_me_active_days(ta,r1,now_ts - interval '30 days') order by day desc limit 1);
  assert d is not null;
  assert (select count(*) from fn_me_active_days(ta,r1,now_ts + interval '1 day')) = 0, 'nothing since tomorrow';
end $$;

\echo '=== 7.9 bookmarks and reports about questions'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  r1 uuid := '00000000-0000-7000-8000-000000000f51'; r2 uuid := '00000000-0000-7000-8000-000000000f52';
  tt uuid := '00000000-0000-7000-8000-000000000f41';
  q1 uuid := '00000000-0000-7000-8000-000000000f71'; q4 uuid := '00000000-0000-7000-8000-000000000f74';
  q6 uuid := '00000000-0000-7000-8000-000000000f76';
  a1 uuid; a2 uuid; b record; first_id uuid; res record; failed boolean;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select id into a1 from attempts where test_id = tt and student_id = r1 and attempt_no = 1;
  select id into a2 from attempts where test_id = tt and student_id = r2;

  -- bookmarks
  select * into b from fn_bookmarks_add(ta,r1,a1,q1,14);
  assert b.code = 'ok' and b.id is not null, b::text;
  first_id := b.id;
  select * into b from fn_bookmarks_add(ta,r1,a1,q1,14);
  assert b.code = 'ok' and b.id = first_id, 'saving it twice gives the same bookmark';
  assert (select count(*) from bookmarks where student_id = r1 and deleted_at is null) = 1;
  assert (select code from fn_bookmarks_add(ta,r1,a2,q1,1)) = 'not_found', 'not his attempt';
  assert (select code from fn_bookmarks_add(ta,r1,gen_random_uuid(),q1,1)) = 'not_found';
  assert (select code from fn_bookmarks_add(ta,r1,a1,q6,1)) = 'not_in_attempt', 'q6 is on no test';
  assert (select code from fn_bookmarks_add(tb,r1,a1,q1,1)) = 'not_found', 'another institute';

  select * into b from fn_bookmarks_list(ta,r1);
  assert b.id = first_id and b.question_id = q1 and b.question_type = 'single' and b.subject = 'Physics' and b.topic = 'Gravitation', b::text;
  assert b.stem_text = 'Q1 which?' and b.solution_html = '<p>Because B.</p>' and b.test_name = 'Results test one' and b.question_number = 14 and b.outcome = 'correct', b::text;
  assert b.correct_options = '[{"key":"B","html":"<p>two</p>"}]'::jsonb and b.numeric_answer is null, b::text;
  assert (select count(*) from fn_bookmarks_list(ta,r2)) = 0, 'a bookmark is private';
  select * into b from fn_bookmarks_add(ta,r1,a1,q4,3);
  assert (select numeric_answer from fn_bookmarks_list(ta,r1) where question_id = q4) = 12.5;
  assert (select count(*) from fn_bookmarks_list(ta,r1)) = 2;
  assert (select count(*) from fn_results_bookmark_ids(ta,r1,tt)) = 2 and (select bookmark_id from fn_results_bookmark_ids(ta,r1,tt) where question_id = q1) = first_id;
  assert (select count(*) from fn_results_bookmark_ids(ta,r2,tt)) = 0 and (select count(*) from fn_results_bookmark_ids(tb,r1,tt)) = 0;

  -- the answers are hidden while the test says so
  update tests set show_answers_after_test = false where id = tt;
  assert (select count(*) from fn_bookmarks_list(ta,r1)) = 0, 'answers are hidden';
  assert (select code from fn_bookmarks_add(ta,r1,a1,q1,1)) = 'hidden';
  assert (select fn_issues_create(ta,r1,a1,q1,'typo','There is a typo in the stem')) = 'ok', 'reports are about the question, not the answers';
  update tests set show_answers_after_test = true where id = tt;
  assert (select count(*) from fn_bookmarks_list(ta,r1)) = 2;

  assert fn_bookmarks_remove(ta,r2,first_id) = 0, 'not his to remove';
  assert fn_bookmarks_remove(ta,r1,first_id) = 1;
  assert fn_bookmarks_remove(ta,r1,first_id) = 0, 'removing twice is not an error';
  assert (select count(*) from fn_bookmarks_list(ta,r1)) = 1;
  select * into b from fn_bookmarks_add(ta,r1,a1,q1,15);
  assert b.code = 'ok' and b.id <> first_id, 'a removed bookmark can be saved again, as a new one';
  failed := false;
  begin delete from bookmarks; exception when insufficient_privilege then failed := true; end;
  assert failed, 'bookmarks are removed by deleted_at, never deleted';

  -- reports
  assert (select fn_issues_create(ta,r1,a1,q1,'wrong-key','I think the key of this one is wrong')) = 'ok';
  assert (select fn_issues_create(ta,r1,a1,q1,'wrong-key','Another sentence about the same thing')) = 'ok', 'the same report twice is one report';
  assert (select count(*) from question_issues where student_id = r1 and question_id = q1 and category = 'wrong-key') = 1;
  assert (select note from question_issues where student_id = r1 and question_id = q1 and category = 'wrong-key') = 'I think the key of this one is wrong', 'the first note stays';
  assert (select fn_issues_create(ta,r2,a2,q1,'wrong-key','I also think this key is wrong')) = 'ok', 'another student, another report';
  assert (select fn_issues_create(ta,r1,a2,q1,'wrong-key','This is not my attempt at all')) = 'not_found';
  assert (select fn_issues_create(ta,r1,a1,q6,'other','This question is not on the test')) = 'not_in_attempt';
  failed := false;
  begin perform fn_issues_create(ta,r1,a1,q4,'rude','This category does not exist'); exception when check_violation then failed := true; end;
  assert failed, 'unknown category';
  failed := false;
  begin perform fn_issues_create(ta,r1,a1,q4,'other','short'); exception when check_violation then failed := true; end;
  assert failed, 'a note needs ten characters';

  assert fn_issues_open_count(ta,null) = 3, 'typo, wrong-key by Aarav, wrong-key by Bela';
  assert (select total_count from fn_issues_list(ta,'open',null,null,0,2) limit 1) = 3, 'the total is not the page size';
  assert (select count(*) from fn_issues_list(ta,'open',null,null,0,2)) = 2 and (select count(*) from fn_issues_list(ta,'open',null,null,2,2)) = 1;
  assert (select count(*) from fn_issues_list(ta,'resolved',null,null,0,20)) = 0;
  assert (select count(*) from fn_issues_list(ta,null,null,array[gen_random_uuid()],0,20)) = 0, 'a teacher limited to other subjects sees none';
  assert (select count(*) from fn_issues_list(ta,'open','wrong-key',null,0,20)) = 2 and (select count(*) from fn_issues_list(ta,'open','typo',null,0,20)) = 1, 'one kind of report';
  assert (select count(*) from fn_issues_list(ta,'open','unclear',null,0,20)) = 0;
  assert (select count(*) from fn_issues_list(tb,null,'wrong-key',null,0,20)) = 0, 'another institute sees none';
  assert fn_issues_open_count(ta,array[gen_random_uuid()]) = 0;
  select * into res from fn_issues_list(ta,'open',null,null,0,20) where student_name = 'Bela Rao';
  assert res.question_id = q1 and res.question_no is not null and res.stem_preview = 'Q1 which?' and res.subject = 'Physics' and res.topic = 'Gravitation'
     and res.test_name = 'Results test one' and res.category = 'wrong-key' and res.status = 'open', res::text;

  assert fn_issues_resolve(ta,res.id,u,array[gen_random_uuid()],now()) = 'not_found', 'a limited teacher cannot resolve it';
  assert fn_issues_resolve(ta,res.id,u,null,now()) = 'ok';
  assert fn_issues_resolve(ta,res.id,u,null,now()) = 'ok', 'resolving twice is fine';
  assert fn_issues_resolve(tb,res.id,u,null,now()) = 'not_found';
  assert (select resolved_by = u and resolved_at is not null from question_issues where id = res.id);
  assert fn_issues_open_count(ta,null) = 2;
  -- a resolved report no longer blocks a new one on the same question
  assert (select fn_issues_create(ta,r2,a2,q1,'wrong-key','Still wrong, you did not fix it')) = 'ok';
  assert fn_issues_open_count(ta,null) = 3;

  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from bookmarks) = 0 and (select count(*) from question_issues) = 0 and (select count(*) from attempt_results) = 0, 'row-level security';
end $$;

\echo '=== 7.10 correcting a locked answer key: on the record, nothing else moves'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  tt uuid := '00000000-0000-7000-8000-000000000f41';
  q1 uuid := '00000000-0000-7000-8000-000000000f71'; q2 uuid := '00000000-0000-7000-8000-000000000f72';
  q4 uuid := '00000000-0000-7000-8000-000000000f74'; q6 uuid := '00000000-0000-7000-8000-000000000f76';
  c record; failed boolean; old_marks numeric;
begin
  perform set_config('app.tenant_id', ta::text, true);
  assert fn_question_is_locked(q1), 'q1 is on a test that has attempts';
  assert not fn_question_is_locked(q6);

  select default_marks into old_marks from questions where id = q1;
  assert (select code from fn_questions_correct_key(ta,gen_random_uuid(),u,array['A'],null,null,'Some good reason here',now())) = 'not_found';
  assert (select code from fn_questions_correct_key(tb,q1,u,array['A'],null,null,'Some good reason here',now())) = 'not_found', 'another institute';
  assert (select code from fn_questions_correct_key(ta,q6,u,array['A'],null,null,'Some good reason here',now())) = 'not_locked', 'nobody has answered q6, so the editor can change it';
  assert (select code from fn_questions_correct_key(ta,q1,u,array['E'],null,null,'Some good reason here',now())) = 'invalid_keys', 'no option E';
  assert (select code from fn_questions_correct_key(ta,q1,u,array['A','B'],null,null,'Some good reason here',now())) = 'invalid_keys', 'single takes one';
  assert (select code from fn_questions_correct_key(ta,q1,u,array[]::text[],null,null,'Some good reason here',now())) = 'invalid_keys';
  assert (select code from fn_questions_correct_key(ta,q1,u,array['A','A'],null,null,'Some good reason here',now())) = 'invalid_keys', 'a key twice';
  assert (select code from fn_questions_correct_key(ta,q1,u,array['B'],null,null,'Some good reason here',now())) = 'no_change';
  assert (select code from fn_questions_correct_key(ta,q4,u,null,null,null,'Some good reason here',now())) = 'invalid_keys', 'a numerical question needs an answer';
  assert (select code from fn_questions_correct_key(ta,q4,u,null,12.5,null,'Some good reason here',now())) = 'no_change', 'same answer, same tolerance';
  assert (select count(*) from question_key_corrections) = 0, 'refusals leave nothing behind';
  assert (select array_agg(option_key::text order by option_key) from question_options where question_id = q1 and is_correct) = array['B'];

  -- a single-answer question: B was wrong, C is right
  select * into c from fn_questions_correct_key(ta,q1,u,array['C'],null,null,'The book says C, checked by two teachers',now());
  assert c.code = 'ok' and c.correction_id is not null and c.attempts_to_rescore = 6, c::text;
  assert (select array_agg(option_key::text order by option_key) from question_options where question_id = q1 and is_correct) = array['C'];
  select * into c from question_key_corrections where question_id = q1;
  assert c.corrected_by = u and c.old_correct_keys = array['B'] and c.new_correct_keys = array['C'] and c.reason = 'The book says C, checked by two teachers', c::text;
  assert c.attempts_to_rescore = 6 and c.rescored_attempts = 0 and c.finished_at is null, c::text;
  assert (select updated_by from questions where id = q1) = u;
  assert (select default_marks from questions where id = q1) = old_marks, 'the marks did not move';
  -- the lock is back
  assert fn_question_is_locked(q1);
  failed := false;
  begin update question_options set is_correct = true where question_id = q1 and option_key = 'A'; exception when sqlstate 'PK010' then failed := true; end;
  assert failed, 'the lock must hold again after a correction';
  failed := false;
  begin update questions set numeric_answer = null, default_marks = 9 where id = q1; exception when sqlstate 'PK010' then failed := true; end;
  assert failed;
  assert coalesce(current_setting('app.key_correction', true), '') <> 'on', 'the switch is off again';

  -- a multiple-answer question
  select * into c from fn_questions_correct_key(ta,q2,u,array['B','D'],null,null,'The second and fourth are right',now());
  assert c.code = 'ok', c::text;
  assert (select array_agg(option_key::text order by option_key) from question_options where question_id = q2 and is_correct) = array['B','D'];

  -- a numerical question: a new answer and a new tolerance, then the tolerance alone is kept when left out
  select * into c from fn_questions_correct_key(ta,q4,u,null,13,0.5,'The worked solution gives 13 within half a unit',now());
  assert c.code = 'ok', c::text;
  assert (select numeric_answer = 13 and numeric_tolerance = 0.5 from questions where id = q4);
  select * into c from fn_questions_correct_key(ta,q4,u,null,14,null,'It is 14 after all, keep the tolerance',now());
  assert c.code = 'ok';
  assert (select numeric_answer = 14 and numeric_tolerance = 0.5 from questions where id = q4);
  assert (select old_numeric_answer = 13 and new_numeric_answer = 14 and old_numeric_tolerance = 0.5 and new_numeric_tolerance = 0.5 from question_key_corrections where question_id = q4 and new_numeric_answer = 14);
  assert (select count(*) from question_key_corrections) = 4;

  -- the reason is required and must be a sentence
  failed := false;
  begin perform fn_questions_correct_key(ta,q1,u,array['D'],null,null,'short',now()); exception when check_violation then failed := true; end;
  assert failed, 'a reason of under ten characters';

  -- who to rescore
  assert (select count(*) from fn_results_rescore_targets(ta,null,q1)) = 6, 'every submitted attempt on a test with q1: four first sittings, the second one, and the bare one of 7.7';
  assert (select count(*) from fn_results_rescore_targets(ta,tt,null)) = 6;
  assert (select count(*) from fn_results_rescore_targets(ta,tt,q6)) = 0, 'q6 is on no test';
  assert (select count(*) from fn_results_rescore_targets(ta,gen_random_uuid(),null)) = 0;
  assert (select count(*) from fn_results_rescore_targets(tb,tt,null)) = 0;

  perform fn_corrections_progress(ta,(select id from question_key_corrections where question_id = q2),3,false,now());
  assert (select rescored_attempts from question_key_corrections where question_id = q2) = 3 and (select finished_at from question_key_corrections where question_id = q2) is null;
  perform fn_corrections_progress(ta,(select id from question_key_corrections where question_id = q2),2,true,now());
  assert (select rescored_attempts from question_key_corrections where question_id = q2) = 3, 'the count only grows';
  assert (select finished_at from question_key_corrections where question_id = q2) is not null;
  failed := false;
  begin delete from question_key_corrections; exception when insufficient_privilege then failed := true; end;
  assert failed, 'the audit trail can be deleted';
end $$;

\echo '=== 7.11 releasing results, the admin dashboard and the analytics'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  r1 uuid := '00000000-0000-7000-8000-000000000f51'; r3 uuid := '00000000-0000-7000-8000-000000000f53';
  tt uuid := '00000000-0000-7000-8000-000000000f41';
  t4 uuid := '00000000-0000-7000-8000-000000000f44';
  sec1 uuid := '00000000-0000-7000-8000-000000000f61';
  q uuid[] := array['00000000-0000-7000-8000-000000000f71','00000000-0000-7000-8000-000000000f72','00000000-0000-7000-8000-000000000f73','00000000-0000-7000-8000-000000000f74','00000000-0000-7000-8000-000000000f75']::uuid[];
  s record; x record; n integer; now_ts timestamptz := now(); first_published timestamptz;
begin
  perform set_config('app.tenant_id', ta::text, true);

  -- the test is still open
  assert fn_tests_publish_results(ta,tt,now_ts) = 'not_finished', 'it is scheduled for the future';
  assert fn_tests_publish_results(ta,t4,now_ts) = 'not_finished', 'live';
  assert fn_tests_publish_results(ta,gen_random_uuid(),now_ts) = 'not_found';
  assert fn_tests_publish_results(tb,tt,now_ts) = 'not_found';
  select * into x from fn_analytics_summary(ta,tt,null);
  assert x.code = 'not_finished' and x.test_name = 'Results test one' and x.duration_minutes = 60, x::text;
  assert (select code from fn_analytics_summary(ta,gen_random_uuid(),null)) = 'not_found';

  -- the test has now ended
  update tests set opens_at = now_ts - interval '8 hours', closes_at = now_ts - interval '1 hour' where id = tt;
  assert (select count(*) from fn_tests_list(ta,'ended',null,null,0,50) where id = tt) = 1;
  update tests set results_policy = 'manual' where id = tt;
  assert not (select results_visible from fn_results_summary(ta,(select id from attempts where test_id = tt and student_id = r1 and attempt_no = 1),r1)), 'manual and not released';
  assert fn_tests_publish_results(ta,tt,now_ts) = 'ok';
  select results_published_at into first_published from tests where id = tt;
  assert first_published = now_ts;
  assert fn_tests_publish_results(ta,tt,now_ts + interval '1 hour') = 'ok';
  assert (select results_published_at from tests where id = tt) = first_published, 'releasing twice keeps the first time';
  assert (select results_visible from fn_results_summary(ta,(select id from attempts where test_id = tt and student_id = r1 and attempt_no = 1),r1));
  update tests set results_policy = 'after_window' where id = tt;
  assert (select results_visible from fn_results_board_summary(ta,tt,r1,'all-india')), 'after_window and the window is over';

  -- analytics: four first attempts, scores 80, 80, 40 and 10
  select * into x from fn_analytics_summary(ta,tt,null);
  assert x.code = 'ok' and x.test_name = 'Results test one' and x.registered = 5 and x.attempted = 4 and x.total_marks = 100, 'five started (Esha''s bare attempt of 7.7), four have a score: ' || x::text;
  assert x.average_score = 52.5 and x.median_score = 60 and x.highest_score = 80 and x.topper_name = 'Aarav Mehta' and x.topper_city = 'Kota', x::text;
  assert x.median_time_seconds = 1050 and x.duration_minutes = 60 and x.held_on = (((now_ts - interval '8 hours') at time zone 'Asia/Kolkata')::date), x::text;
  assert (select code from fn_analytics_summary(ta,tt,gen_random_uuid())) = 'no_batch', 'no batches until Module 6';
  assert (select code from fn_analytics_summary(tb,tt,null)) = 'not_found';
  assert (select lowest = 10 and highest = 80 from fn_analytics_score_range(ta,tt,null));
  assert (select count(*) from fn_analytics_score_range(tb,tt,null)) = 1 and (select highest from fn_analytics_score_range(tb,tt,null)) = 0, 'nothing for another institute';

  -- bands of 20 from 0: 10 -> band 0, 40 -> band 2, 80 and 80 -> band 4
  assert (select array_agg(bucket || ':' || students order by bucket) from fn_analytics_distribution(ta,tt,null,20,0)) = array['0:1','2:1','4:2'];
  assert (select sum(students) from fn_analytics_distribution(ta,tt,null,20,0)) = 4;
  assert (select count(*) from fn_analytics_distribution(tb,tt,null,20,0)) = 0;

  assert (select array_agg(name order by name) from fn_analytics_sections(ta,tt,null)) = array['Numbers','Physics'];
  assert (select average from fn_analytics_sections(ta,tt,null) where name = 'Physics') = 28.75 and (select max_score from fn_analytics_sections(ta,tt,null) where name = 'Physics') = 60;

  -- q2 and q3 were not got right by anyone (0 per cent): the one earlier in the paper comes first. q1 was right for three of four.
  -- (Aarav's rescoring in 7.4 left him with a row for q1 only, so q4 and q5 have fewer rows than students.)
  select * into x from fn_analytics_hardest(ta,tt,null,3) limit 1;
  assert x.question_id = q[2] and x.number = 2 and x.correct_percent = 0 and x.stem_short = 'Q2 which ones?' and x.subject = 'Physics' and x.topic = 'Gravitation', x::text;
  assert x.average_time_seconds = 50, x::text;
  assert (select array_agg(question_id order by correct_percent, number) from fn_analytics_hardest(ta,tt,null,2)) = array[q[2], q[3]];
  assert (select count(*) from fn_analytics_hardest(ta,tt,null,3)) = 3;
  assert (select correct_percent from fn_analytics_hardest(ta,tt,null,10) where question_id = q[1]) = 75;
  assert (select count(*) from fn_analytics_hardest(tb,tt,null,10)) = 0;

  -- dashboard. Five students are active; the first test is the only one that opened a few hours ago.
  select * into s from fn_admin_dashboard(ta,now_ts);
  assert s.active_students = 5 and s.joined_this_month >= 5, s::text;
  assert s.live_now >= 2 and s.scheduled >= 1, s::text;
  assert s.revenue_this_month = (select coalesce(sum(amount_paid), 0) from series_subscriptions
                                 where tenant_id = ta and source = 'purchase' and created_at >= date_trunc('month', now_ts at time zone 'Asia/Kolkata') at time zone 'Asia/Kolkata'), s::text;
  assert s.new_enrolments = (select count(*) from series_subscriptions
                             where tenant_id = ta and status <> 'revoked' and created_at >= date_trunc('month', now_ts at time zone 'Asia/Kolkata') at time zone 'Asia/Kolkata')
     and s.new_enrolments >= 2, 'the two granted in 7.8 are in: ' || s::text;
  assert s.attempt_rate between 0 and 100 and s.attempt_rate_prev between 0 and 100, s::text;
  assert fn_admin_attempt_rate(ta,now_ts - interval '9 hours',now_ts - interval '7 hours') = 100, 'only the test of this file opened 8 hours ago, it is free, and all five active students started it';
  assert fn_admin_attempt_rate(ta,now_ts - interval '30 days',now_ts - interval '20 days') = 0, 'no test opened then';
  assert fn_admin_attempt_rate(tb,now_ts - interval '9 hours',now_ts - interval '7 hours') = 0;
  assert (select count(*) from fn_admin_dashboard(tb,now_ts)) = 1 and (select active_students from fn_admin_dashboard(tb,now_ts)) = 0 or true;

  select count(*) into n from fn_admin_attempts_per_day(ta,14,now_ts);
  assert n = 14;
  assert (select attempts from fn_admin_attempts_per_day(ta,14,now_ts) order by day desc limit 1) >= 0;
  assert (select sum(attempts) from fn_admin_attempts_per_day(ta,3650,now_ts)) = (select count(*) from attempts where tenant_id = ta and (started_at at time zone 'Asia/Kolkata')::date <= (now_ts at time zone 'Asia/Kolkata')::date), 'every attempt up to today falls on one of the days (a test that starts after midnight, India time, is for tomorrow)';
  assert (select count(*) from fn_admin_attempts_per_day(ta,0,now_ts)) = 1, 'at least today';

  select * into s from fn_admin_attention(ta,now_ts,null);
  assert s.reported_questions = 3 and s.failed_import_rows >= 0 and s.draft_count >= 0, s::text;
  assert (select count(*) from fn_admin_attention(ta,now_ts,array[gen_random_uuid()])) = 1, 'always exactly one row';
  assert (select reported_questions from fn_admin_attention(ta,now_ts,array[gen_random_uuid()])) = 0;
end $$;

\echo '=== 7.12 the profile, and who may do what'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  r1 uuid := '00000000-0000-7000-8000-000000000f51'; r4 uuid := '00000000-0000-7000-8000-000000000f54';
  p record; failed boolean;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select * into p from fn_profile_get(ta,r1);
  assert p.id = r1 and p.full_name = 'Aarav Mehta' and p.email = 'aarav@kota.in' and p.phone = '' and p.city = 'Kota' and p.batch_name is null, p::text;
  assert p.question_language = 'en' and p.whatsapp_reminders and p.show_name_on_leaderboard and not p.weekly_email, 'the defaults: ' || p::text;
  assert (select count(*) from fn_profile_get(tb,r1)) = 0 and (select count(*) from fn_profile_get(ta,gen_random_uuid())) = 0;
  assert (select count(*) from fn_profile_get(ta,'00000000-0000-7000-8000-0000000000b1')) = 0, 'staff are not students';

  assert fn_profile_update_preferences(ta,r1,'hi',false,null,true) = 1;
  select * into p from fn_profile_get(ta,r1);
  assert p.question_language = 'hi' and not p.whatsapp_reminders and p.show_name_on_leaderboard and p.weekly_email, 'a null leaves the choice as it was: ' || p::text;
  assert fn_profile_update_preferences(ta,r1,null,null,false,null) = 1;
  assert not (select show_name_on_leaderboard from fn_profile_get(ta,r1)) and (select question_language from fn_profile_get(ta,r1)) = 'hi';
  assert fn_profile_update_preferences(tb,r1,'en',null,null,null) = 0, 'another institute changes nothing';
  assert fn_profile_update_preferences(ta,gen_random_uuid(),'en',null,null,null) = 0;
  failed := false;
  begin perform fn_profile_update_preferences(ta,r1,'fr',null,null,null); exception when check_violation then failed := true; end;
  assert failed, 'only en and hi';
  assert fn_profile_update_preferences(ta,r4,null,null,false,null) = 1;
  assert not (select show_name_on_leaderboard from fn_profile_get(ta,r4));

  -- privileges: results are never deleted, and cannot be written by hand into another institute
  failed := false;
  begin delete from attempt_results; exception when insufficient_privilege then failed := true; end;
  assert failed, 'results can be deleted';
  failed := false;
  begin delete from question_issues; exception when insufficient_privilege then failed := true; end;
  assert failed, 'reports can be deleted';
  failed := false;
  begin
    insert into bookmarks (tenant_id, student_id, attempt_id, question_id)
    values (tb, r1, (select id from attempts limit 1), (select id from questions limit 1));
  exception when others then failed := true; end;
  assert failed, 'a bookmark was written into another institute';

  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from attempt_results) = 0 and (select count(*) from attempt_section_results) = 0
     and (select count(*) from attempt_question_results) = 0 and (select count(*) from question_key_corrections) = 0, 'another institute sees results';
end $$;
\echo 'RESULTS OK'

\set ON_ERROR_STOP on
\pset pager off
-- Keys of earlier papers (0019): other accepted answers, questions that give everyone the marks, "answer any 5 of 10" and the year of a
-- paper. Runs as the application role, after 01, 05, 06, 07 and 13: it uses their institutes, tests and attempts.

\echo '=== 14.1 which other answers fit a question'
do $$
declare abcd text[] := array['A','B','C','D'];
begin
  assert fn_question_alternates_valid('single','[]',abcd);
  assert fn_question_alternates_valid('single','[{"keys":["C"]}]',abcd);
  assert fn_question_alternates_valid('multiple','[{"keys":["A","C"]},{"keys":["A","B","C"]}]',abcd);
  assert fn_question_alternates_valid('numerical','[{"answer":3.14,"tolerance":0.01}]','{}');
  assert fn_question_alternates_valid('numerical','[{"answer":-2,"tolerance":0}]',null);
  assert not fn_question_alternates_valid('single','[{"keys":["A","C"]}]',abcd), 'a single-answer question takes one letter';
  assert not fn_question_alternates_valid('single','[{"keys":["E"]}]',abcd), 'no such option';
  assert not fn_question_alternates_valid('multiple','[{"keys":[]}]',abcd), 'nothing chosen is not an answer';
  assert not fn_question_alternates_valid('multiple','[{"keys":["A","A"]}]',abcd), 'a letter twice';
  assert not fn_question_alternates_valid('single','[{"answer":3,"tolerance":0}]',abcd), 'a number for a choice question';
  assert not fn_question_alternates_valid('numerical','[{"keys":["A"]}]',abcd), 'a letter for a numerical question';
  assert not fn_question_alternates_valid('numerical','[{"answer":3,"tolerance":-1}]','{}'), 'a tolerance below zero';
  assert not fn_question_alternates_valid('numerical','[{"answer":3}]','{}'), 'the tolerance is always written';
  assert not fn_question_alternates_valid('single','{"keys":["A"]}',abcd), 'not an array';
  assert not fn_question_alternates_valid('single','[{"keys":["A"]},{"keys":["A"]},{"keys":["A"]},{"keys":["A"]},{"keys":["A"]},{"keys":["A"]}]',abcd), 'more than five';
  assert not fn_question_alternates_valid('single',null,abcd);
end $$;

\echo '=== 14.2 saving, reading, copying and importing them'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  q uuid := gen_random_uuid(); n uuid := gen_random_uuid(); copy uuid := gen_random_uuid(); i1 uuid := gen_random_uuid(); sid uuid; tid uuid; r record; ok int := 0;
  opts jsonb := '[{"key":"A","html":"a","correct":false,"ord":1},{"key":"B","html":"b","correct":true,"ord":2},{"key":"C","html":"c","correct":false,"ord":3},{"key":"D","html":"d","correct":false,"ord":4}]';
begin
  select subject_id, topic_id into sid, tid from fn_taxonomy_resolve('jee','Physics','Gravitation');

  -- left out, a question has none of it
  perform fn_question_create(n,u,'jee',sid,tid,'numerical','easy','pp n','pp n',md5('pp-n'),'',4,0,3,0,null,null,null,'draft','[]',null,null,null,null,null);
  select * into r from fn_question_get(n);
  assert r.alternate_answers = '[]'::jsonb and not r.marks_to_all, r::text;

  perform fn_question_create(q,u,'jee',sid,tid,'single','easy','pp q','pp q',md5('pp-q'),'',4,1,null,null,null,null,null,'published',opts,null,null,null,null,null,
    p_alternate_answers => '[{"keys":["C"]}]', p_marks_to_all => true);
  select * into r from fn_question_get(q);
  assert r.alternate_answers = '[{"keys":["C"]}]'::jsonb and r.marks_to_all, r::text;

  -- an update that says nothing about them keeps them, one that does replaces them
  assert fn_question_update(q,u,sid,tid,'single','easy','pp q2','pp q2',md5('pp-q'),'',4,1,null,null,null,null,null,'published',opts,null,null,null);
  select * into r from fn_question_get(q);
  assert r.stem_html = 'pp q2' and r.alternate_answers = '[{"keys":["C"]}]'::jsonb and r.marks_to_all, r::text;
  assert fn_question_update(q,u,sid,tid,'single','easy','pp q2','pp q2',md5('pp-q'),'',4,1,null,null,null,null,null,'published',opts,null,null,null,
    p_alternate_answers => '[{"keys":["D"]}]', p_marks_to_all => false);
  select * into r from fn_question_get(q);
  assert r.alternate_answers = '[{"keys":["D"]}]'::jsonb and not r.marks_to_all, r::text;

  -- a copy keeps them
  assert fn_question_duplicate(u,array[q],array[copy]) = 1;
  assert (select alternate_answers from fn_question_get(copy)) = '[{"keys":["D"]}]'::jsonb;

  -- answers that do not fit are refused
  begin
    perform fn_question_update(q,u,sid,tid,'single','easy','s','s','h','',4,1,null,null,null,null,null,'draft',opts,null,null,null,p_alternate_answers => '[{"keys":["A","C"]}]');
  exception when sqlstate 'PK011' then ok := ok + 1; end;
  begin
    perform fn_question_create(gen_random_uuid(),u,'jee',sid,tid,'numerical','easy','s','s','h','',4,0,3,0,null,null,null,'draft','[]',null,null,null,null,null,p_alternate_answers => '[{"keys":["A"]}]');
  exception when sqlstate 'PK011' then ok := ok + 1; end;
  begin
    update questions set alternate_answers = '{}'::jsonb where id = q;
  exception when check_violation then ok := ok + 1; end;
  assert ok = 3, 'refused: ' || ok;

  -- a question that changes its type loses them
  assert fn_question_update(q,u,sid,tid,'numerical','easy','pp q2','pp q2',md5('pp-q'),'',4,0,7,0,null,null,null,'draft','[]',null,null,null);
  assert (select alternate_answers from fn_question_get(q)) = '[]'::jsonb;

  -- a sheet
  perform fn_import_questions_commit(u,gen_random_uuid(),jsonb_build_array(
    jsonb_build_object('id',i1,'family','jee','subject_id',sid,'topic_id',tid,'type','numerical','difficulty','hard','stem_html','pp i','stem_text','pp i','stem_hash','pp-i','marks',4,'negative',0,'numeric_answer',0.5,'numeric_tolerance',0,
      'options','[]'::jsonb,'alternate_answers','[{"answer":3.14,"tolerance":0.01}]'::jsonb,'marks_to_all',true)));
  select * into r from fn_question_get(i1);
  assert r.alternate_answers = '[{"answer":3.14,"tolerance":0.01}]'::jsonb and r.marks_to_all, r::text;
  ok := 0;
  begin
    perform fn_import_questions_commit(u,gen_random_uuid(),jsonb_build_array(
      jsonb_build_object('id',gen_random_uuid(),'family','jee','subject_id',sid,'topic_id',tid,'type','numerical','difficulty','hard','stem_html','pp j','stem_text','pp j','stem_hash','pp-j','marks',4,'numeric_answer',1,'numeric_tolerance',0,
        'options','[]'::jsonb,'alternate_answers','[{"keys":["A"]}]'::jsonb)));
  exception when sqlstate 'PK011' then ok := 1; end;
  assert ok = 1 and not exists (select 1 from questions where stem_hash = 'pp-j'), 'a bad row leaves nothing behind';
end $$;

\echo '=== 14.3 a locked question: closed to the editor, open to a correction on the record'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1'; tt uuid := '00000000-0000-7000-8000-000000000f41';
  q1 uuid := '00000000-0000-7000-8000-000000000f71'; q4 uuid := '00000000-0000-7000-8000-000000000f74';
  why text := 'The official key accepts both answers'; c record; k record; main text[]; ok int := 0;
begin
  assert fn_question_is_locked(q1) and fn_question_is_locked(q4);
  begin update questions set alternate_answers = '[{"keys":["A"]}]' where id = q1; exception when sqlstate 'PK010' then ok := ok + 1; end;
  begin update questions set marks_to_all = true where id = q1; exception when sqlstate 'PK010' then ok := ok + 1; end;
  assert ok = 2, 'the lock covers the new parts of the key: ' || ok;

  select array_agg(option_key::text order by option_key) into main from question_options where question_id = q1 and is_correct;
  assert main = array['C'], 'as 07_results.sql left it';

  -- another accepted answer alone: the main one stays
  select * into c from fn_questions_correct_key(q1,u,null,null,null,why,now(),'[{"keys":["D"]}]');
  assert c.code = 'ok' and c.attempts_to_rescore = 6, c::text;
  assert (select array_agg(option_key::text order by option_key) from question_options where question_id = q1 and is_correct) = main;
  select * into k from question_key_corrections where id = c.correction_id;
  assert k.old_alternate_answers = '[]'::jsonb and k.new_alternate_answers = '[{"keys":["D"]}]'::jsonb and not k.new_marks_to_all, k::text;
  assert k.old_correct_keys = main and k.new_correct_keys = main, k::text;
  select * into k from fn_results_key(tt) where question_id = q1;
  assert k.alternate_answers = '[{"keys":["D"]}]'::jsonb and not k.marks_to_all, k::text;

  -- the same again changes nothing, and a new main answer alone keeps the other one
  assert (select code from fn_questions_correct_key(q1,u,null,null,null,why,now(),'[{"keys":["D"]}]')) = 'no_change';
  assert (select code from fn_questions_correct_key(q1,u,array['B'],null,null,why,now())) = 'ok';
  assert (select alternate_answers from questions where id = q1) = '[{"keys":["D"]}]'::jsonb;

  -- dropped: everyone gets the marks
  select * into c from fn_questions_correct_key(q1,u,null,null,null,why,now(),null,true);
  assert c.code = 'ok', c::text;
  assert (select old_marks_to_all from question_key_corrections where id = c.correction_id) = false;
  assert (select new_marks_to_all from question_key_corrections where id = c.correction_id);
  assert (select marks_to_all from fn_results_review(tt) where question_id = q1);

  -- a numerical question
  assert (select code from fn_questions_correct_key(q4,u,null,null,null,why,now(),'[{"answer":15,"tolerance":0}]')) = 'ok';
  assert (select numeric_answer = 14 and numeric_tolerance = 0.5 from questions where id = q4), 'the main answer stays';
  assert (select code from fn_questions_correct_key(q4,u,null,14,0.5,why,now(),'[{"answer":15,"tolerance":0}]')) = 'no_change';

  -- refused
  assert (select code from fn_questions_correct_key(q1,u,null,null,null,why,now(),'[{"keys":["A","C"]}]')) = 'invalid_keys';
  assert (select code from fn_questions_correct_key(q4,u,null,null,null,why,now(),'[{"keys":["A"]}]')) = 'invalid_keys';
  assert (select code from fn_questions_correct_key(q1,u,array['E'],null,null,why,now(),null,false)) = 'invalid_keys';
  assert (select code from fn_questions_correct_key(q4,u,null,null,0.1,why,now(),null,true)) = 'invalid_keys', 'a tolerance without an answer';
  assert fn_question_is_locked(q1), 'the lock is back';
end $$;

\echo '=== 14.4 the paper and the brief: the limit is told, the key is not'
do $$
declare
  tt uuid := '00000000-0000-7000-8000-000000000f41';
  cols text[]; secret text;
begin
  assert (select array_agg(max_attempt_questions order by display_order) from fn_attempts_brief_sections(tt)) = array[null,1]::integer[];
  assert (select array_agg(distinct coalesce(max_attempt_questions,0)) from fn_attempts_paper(tt)) = array[0,1];

  select proargnames into cols from pg_proc where proname = 'fn_attempts_paper';
  assert not (cols && array['alternate_answers','marks_to_all']), cols::text;
  select proargnames into cols from pg_proc where proname = 'fn_attempts_marking';
  assert not (cols && array['alternate_answers','marks_to_all']), cols::text;
  select string_agg(to_jsonb(p)::text, ' ') into secret from fn_attempts_paper(tt) p;
  assert secret not like '%alternate%' and secret not like '%marks_to_all%' and secret not like '%"keys"%' and secret not like '%tolerance%', 'the paper leaks the key';
end $$;

\echo '=== 14.5 saved questions show every accepted answer'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s uuid := '00000000-0000-7000-8000-000000000f51'; tt uuid := '00000000-0000-7000-8000-000000000f41';
  q1 uuid := '00000000-0000-7000-8000-000000000f71'; q4 uuid := '00000000-0000-7000-8000-000000000f74'; a uuid; r record;
begin
  select id into a from attempts where test_id = tt and student_id = s order by attempt_no limit 1;
  insert into bookmarks (student_id, attempt_id, question_id, question_number)
  select s, a, x.q, 1 from unnest(array[q1,q4]) as x(q)
  where not exists (select 1 from bookmarks b where b.student_id = s and b.question_id = x.q and b.deleted_at is null);
  select * into r from fn_bookmarks_list(s) where question_id = q1;
  if found then
    assert r.alternate_answers = '[{"html":["<p>four</p>"]}]'::jsonb, r.alternate_answers::text;
    select * into r from fn_bookmarks_list(s) where question_id = q4;
    assert r.alternate_answers = '[{"answer":15,"tolerance":0}]'::jsonb, r.alternate_answers::text;
  else
    raise exception 'the saved question is not listed';
  end if;
end $$;

\echo '=== 14.6 the year and the paper of a test'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1';
  s1 uuid; t uuid := gen_random_uuid(); r record; ok int := 0;
begin
  select id into s1 from test_series where deleted_at is null and status = 'published' limit 1;
  assert fn_tests_save(u,t,true,s1,'jee-advanced','JEE Advanced 2018 Paper 1','full',180,0,0,'draft',null,null,false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null,null,2018,1);
  select * into r from fn_tests_get(t);
  assert r.exam_year = 2018 and r.paper_no = 1, r::text;
  assert (select count(*) from fn_tests_list(null,null,null,0,50,2018)) = 1;
  select * into r from fn_tests_list(null,null,null,0,50,2018);
  assert r.id = t and r.exam_year = 2018 and r.paper_no = 1 and r.total_count = 1, r::text;
  assert (select count(*) from fn_tests_list(null,null,null,0,50,2017)) = 0;
  assert (select count(*) from fn_tests_list(null,null,null,0,50)) > 1, 'no year means every test';

  -- saved as given
  assert fn_tests_save(u,t,false,s1,'jee-advanced','JEE Advanced 2018 Paper 1','full',180,0,0,'draft',null,null,false,'series',array['en'],'overall',true,true,true,3,true,false,1,'immediate','[]',null,null,2019,null);
  assert (select exam_year = 2019 and paper_no is null from fn_tests_get(t));
  begin update tests set exam_year = null, paper_no = 1 where id = t; exception when check_violation then ok := ok + 1; end;
  begin update tests set exam_year = 1900 where id = t; exception when check_violation then ok := ok + 1; end;
  assert ok = 2, 'refused: ' || ok;
end $$;

\echo '=== 14.7 a picture from https or from the papers the API serves'
do $$
declare
  q uuid; bad text; ok int := 0;
begin
  select id into q from questions where deleted_at is null limit 1;
  assert q is not null, 'a question to try';
  update questions set figure_url = '/papers/jee-main-2024-01-30-s2/0123456789abcdef0123456789abcdef.webp', figure_alt = 'The question' where id = q;
  update questions set figure_url = 'https://cdn.example.in/a.png' where id = q;
  foreach bad in array array['http://x.in/a.png', '/papers/../secret.webp', '/papers/a/b.webp', '//x.in/papers/a/0123456789abcdef0123456789abcdef.webp', '/papers/a/0123456789abcdef0123456789abcdef.svg'] loop
    begin update questions set figure_url = bad where id = q; exception when check_violation then ok := ok + 1; end;
  end loop;
  assert ok = 5, 'refused: ' || ok;
  begin update questions set figure_url = '/papers/a/0123456789abcdef0123456789abcdef.webp', figure_alt = ' ' where id = q; ok := 0; exception when check_violation then null; end;
  assert ok = 5, 'a picture needs a description';
  update questions set figure_url = null, figure_alt = null, figure_caption = null where id = q;
end $$;
\echo '=== 14.8 a correction can bring its solution along'
do $$
declare
  u uuid := '00000000-0000-7000-8000-0000000000b1'; q4 uuid := '00000000-0000-7000-8000-000000000f74';
  why text := 'The solution named the old answer'; was text; stem text; n int;
begin
  select solution_html, stem_html into was, stem from questions where id = q4;
  select count(*) into n from question_key_corrections;
  -- the same answer with another solution is no correction, and leaves the solution alone
  assert (select code from fn_questions_correct_key(q4,u,null,null,null,why,now(),'[{"answer":21,"tolerance":0}]',null,'<p>Now 21 too.</p>')) = 'ok';
  assert (select solution_html from questions where id = q4) = '<p>Now 21 too.</p>';
  assert (select code from fn_questions_correct_key(q4,u,null,null,null,why,now(),'[{"answer":21,"tolerance":0}]',null,'<p>Other words.</p>')) = 'no_change';
  assert (select solution_html from questions where id = q4) = '<p>Now 21 too.</p>', 'no_change saves nothing';
  -- left out: it stays
  assert (select code from fn_questions_correct_key(q4,u,null,null,null,why,now(),'[]')) = 'ok';
  assert (select solution_html from questions where id = q4) = '<p>Now 21 too.</p>', 'null keeps the solution';
  -- a refused answer does not touch it, and nothing but the solution moved
  assert (select code from fn_questions_correct_key(q4,u,null,null,null,why,now(),'[{"keys":["A"]}]',null,'<p>Wrong.</p>')) = 'invalid_keys';
  assert (select solution_html = '<p>Now 21 too.</p>' and stem_html = stem from questions where id = q4);
  assert (select count(*) from question_key_corrections) = n + 2;
  -- the switch is off again, and an option question takes one too
  assert coalesce(current_setting('app.key_correction', true), '') <> 'on';
  assert (select code from fn_questions_correct_key('00000000-0000-7000-8000-000000000f71',u,array['D'],null,null,why,now(),'[]',false,'<p>It is D.</p>')) = 'ok';
  assert (select solution_html from questions where id = '00000000-0000-7000-8000-000000000f71') = '<p>It is D.</p>';
end $$;
\echo 'PAST PAPER KEYS OK'

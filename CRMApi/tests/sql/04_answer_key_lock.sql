\set ON_ERROR_STOP on
\echo '=== 15 answer-key lock (fn_question_is_locked forced true for Q 101)'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  q uuid := '00000000-0000-7000-8000-000000000101'; sid uuid; tid uuid; ok int := 0; r record;
  keep jsonb := '[{"key":"A","html":"a","correct":false,"ord":1},{"key":"B","html":"b","correct":true,"ord":2},{"key":"C","html":"c","correct":false,"ord":3},{"key":"D","html":"d","correct":false,"ord":4}]';
begin
  perform set_config('app.tenant_id', ta::text, true);
  select subject_id, topic_id into sid, tid from fn_taxonomy_resolve(ta,'jee','Physics','Gravitation');
  assert (select is_locked from fn_question_usage(ta,q));
  -- allowed: text, solution, difficulty, topic, option text, status, passage-free fields
  assert fn_question_update(ta,q,u,sid,tid,'single','hard','<p>typo fixed</p>','typo fixed',md5('z'),'<p>better solution</p>',4,1,null,null,null,null,null,'published',
    replace(replace(keep::text,'"a"','"aa"'),'"b"','"bb"')::jsonb,null,null,null);
  select * into r from fn_question_get(ta,q);
  assert r.stem_html = '<p>typo fixed</p>' and r.options->0->>'html' = 'aa' and (r.options->1->>'correct')::boolean;
  -- refused: marks, negative, type, correct option, numeric answer
  begin perform fn_question_update(ta,q,u,sid,tid,'single','hard','s','s','h','',5,1,null,null,null,null,null,'published',keep,null,null,null); exception when sqlstate 'PK010' then ok := ok + 1; end;
  begin perform fn_question_update(ta,q,u,sid,tid,'single','hard','s','s','h','',4,2,null,null,null,null,null,'published',keep,null,null,null); exception when sqlstate 'PK010' then ok := ok + 1; end;
  begin perform fn_question_update(ta,q,u,sid,tid,'multiple','hard','s','s','h','',4,1,null,null,null,null,null,'published',keep,null,null,null); exception when sqlstate 'PK010' then ok := ok + 1; end;
  begin perform fn_question_update(ta,q,u,sid,tid,'single','hard','s','s','h','',4,1,null,null,null,null,null,'published','[{"key":"A","html":"a","correct":true,"ord":1},{"key":"B","html":"b","correct":false,"ord":2},{"key":"C","html":"c","correct":false,"ord":3},{"key":"D","html":"d","correct":false,"ord":4}]'::jsonb,null,null,null); exception when sqlstate 'PK010' then ok := ok + 1; end;
  -- direct change of the key behind the service's back
  begin update question_options set is_correct = not is_correct where question_id = q and option_key = 'C'; exception when sqlstate 'PK010' then ok := ok + 1; end;
  begin delete from question_options where question_id = q and option_key = 'D'; exception when sqlstate 'PK010' then ok := ok + 1; end;
  begin insert into question_options (tenant_id, question_id, option_key, body_html, display_order) values (ta, q, 'E', 'e', 5); exception when sqlstate 'PK010' then ok := ok + 1; end;
  begin update questions set default_marks = 9 where id = q; exception when sqlstate 'PK010' then ok := ok + 1; end;
  assert ok = 8, 'locked checks: ' || ok;
  -- a question that is not locked still changes
  assert fn_question_update(ta,(select id from questions where stem_hash = md5('3')),u,sid,tid,'single','easy','s','s','h','',9,1,null,null,null,null,null,'draft','[]',null,null,null) is not null;
  -- the failed attempts left the key untouched
  select * into r from fn_question_get(ta,q);
  assert r.marks_correct = 4 and r.marks_lost = 1 and r.type = 'single';
  -- archive and duplicate of a locked question are allowed
  assert fn_question_archive(ta,u,array[q]) = 1;
  assert fn_question_duplicate(ta,u,array[q],array[gen_random_uuid()]) = 1;
end $$;
\echo 'LOCK OK'

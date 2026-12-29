\set ON_ERROR_STOP on
\echo '=== 16 moving a question to another exam group'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  q uuid := gen_random_uuid(); jsid uuid; jtid uuid; nsid uuid; ntid uuid; r record; failed boolean := false;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select subject_id, topic_id into jsid, jtid from fn_taxonomy_resolve(ta,'jee','Physics','Gravitation');
  select subject_id, topic_id into nsid, ntid from fn_taxonomy_resolve(ta,'neet','Physics',(select topic_name from fn_taxonomy_list(ta) where family='neet' and subject_name='Physics' and topic_name is not null limit 1));
  perform fn_question_create(ta,q,u,'jee',jsid,jtid,'numerical','easy','<p>move me</p>','move me',md5('move'),'',4,0,5,0,null,null,null,'draft','[]',null,null,null,null,null);
  -- a subject of another group without moving the question fails in the database
  begin
    perform fn_question_update(ta,q,u,nsid,ntid,'numerical','easy','<p>move me</p>','move me',md5('move'),'',4,0,5,0,null,null,null,'draft','[]',null,null,null);
  exception when foreign_key_violation then failed := true; end;
  assert failed, 'subject of another exam group was accepted';
  -- with the new group it works
  assert fn_question_update(ta,q,u,nsid,ntid,'numerical','easy','<p>move me</p>','move me',md5('move'),'',4,0,5,0,null,null,null,'draft','[]',null,null,null,'neet');
  select * into r from fn_question_get(ta,q);
  assert r.family = 'neet', 'family is ' || r.family;
end $$;
\echo 'MOVE OK'

\set ON_ERROR_STOP on
\pset pager off
\echo '=== 14 import: create, get (creator only), errors, claim once, commit, cancel, stale cleanup'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2';
  u uuid := '00000000-0000-7000-8000-0000000000b1'; other uuid := '00000000-0000-7000-8000-0000000000c1';
  j uuid := gen_random_uuid(); j2 uuid := gen_random_uuid(); r record; n int; sid uuid; tid uuid; q1 uuid := gen_random_uuid(); q2 uuid := gen_random_uuid(); rows jsonb;
begin
  perform set_config('app.tenant_id', ta::text, true);
  perform fn_import_create(ta,j,u,'questions','sheet.xlsx','Sheet1',1234,'\x504b0304'::bytea,5,3,2,0,false,
    '[{"row":4,"column_name":"Topic","message":"Topic not found","fix":"Did you mean Gravitation?"},{"row":9,"column_name":"Option C","message":"empty","fix":"fill it"},{"row":4,"column_name":"Type","message":"bad","fix":null}]');
  select * into r from fn_import_get(ta,u,j);
  assert r.status = 'previewed' and r.total_rows = 5 and r.valid_rows = 3 and r.error_rows = 2 and r.file_name = 'sheet.xlsx';
  assert not exists (select 1 from fn_import_get(ta,other,j)), 'another user must not see the job';
  assert not exists (select 1 from fn_import_get(tb,u,j)), 'another institute must not see the job';
  select count(*) into n from fn_import_errors(ta,u,j); assert n = 3;
  select * into r from fn_import_errors(ta,u,j) limit 1; assert r.row_number = 4 and r.column_name = 'Topic';
  assert (select count(*) from fn_import_errors(ta,other,j)) = 0;
  -- first claim returns the file; second returns nothing
  select * into r from fn_import_claim(ta,u,j);
  assert r.kind = 'questions' and r.file_content = '\x504b0304'::bytea;
  assert not exists (select 1 from fn_import_claim(ta,u,j)), 'double claim';
  assert (select status from fn_import_get(ta,u,j)) = 'processing';
  -- commit two questions
  select subject_id, topic_id into sid, tid from fn_taxonomy_resolve(ta,'jee','Physics','Gravitation');
  rows := jsonb_build_array(
    jsonb_build_object('id',q1,'family','jee','subject_id',sid,'topic_id',tid,'type','single','difficulty','easy','stem_html','<p>one</p>','stem_text','one','stem_hash','h1','solution_html','','marks',4,'negative',1,
      'options', jsonb_build_array(jsonb_build_object('key','A','html','a','correct',true,'ord',1),jsonb_build_object('key','B','html','b','correct',false,'ord',2))),
    jsonb_build_object('id',q2,'family','jee','subject_id',sid,'topic_id',tid,'type','numerical','difficulty','hard','stem_html','<p>two</p>','stem_text','two','stem_hash','h2','marks',4,'negative',0,'numeric_answer',7,'numeric_tolerance',0.5,
      'figure_url','https://cdn.x.in/f.png','figure_alt','fig','options','[]'::jsonb));
  assert fn_import_questions_commit(ta,u,j,rows) = 2;
  select * into r from fn_import_get(ta,u,j);
  assert r.status = 'completed' and r.imported_rows = 2;
  assert (select file_content from import_jobs where id = j) is null, 'file must be dropped';
  assert (select count(*) from questions where id in (q1,q2) and status = 'draft' and created_by = u) = 2;
  assert (select count(*) from question_options where question_id = q1) = 2 and (select count(*) from question_options where question_id = q2) = 0;
  assert (select numeric_answer from questions where id = q2) = 7 and (select figure_alt from questions where id=q2) = 'fig';
  -- existing hashes
  assert (select count(*) from fn_question_existing_hashes(ta, array['h1','h2','nope'])) = 2;
  assert (select count(*) from fn_question_existing_hashes(tb, array['h1','h2'])) = 0;
  -- a bad row rolls everything back
  begin
    perform fn_import_questions_commit(ta,u,j,jsonb_build_array(
      jsonb_build_object('id',gen_random_uuid(),'family','jee','subject_id',sid,'topic_id',tid,'type','single','difficulty','easy','stem_html','x','stem_text','x','stem_hash','h9','marks',4,'negative',1,'options','[]'::jsonb),
      jsonb_build_object('id',gen_random_uuid(),'family','neet','subject_id',sid,'topic_id',tid,'type','single','difficulty','easy','stem_html','x','stem_text','x','stem_hash','h8','marks',4,'negative',1,'options','[]'::jsonb)));
    assert false, 'family mismatch accepted';
  exception when foreign_key_violation then null; end;
  assert (select count(*) from questions where stem_hash in ('h9','h8')) = 0, 'partial import left rows behind';

  -- cancel
  perform fn_import_create(ta,j2,u,'questions','b.csv','CSV file',10,'\x41'::bytea,1,1,0,0,false,'[]');
  call sp_import_cancel(ta,other,j2);
  assert (select status from fn_import_get(ta,u,j2)) = 'previewed', 'someone else cancelled it';
  call sp_import_cancel(ta,u,j2);
  assert (select status from fn_import_get(ta,u,j2)) = 'cancelled' and (select file_content from import_jobs where id=j2) is null;
  assert not exists (select 1 from fn_import_claim(ta,u,j2)), 'cancelled job claimed';
  -- fail
  perform fn_import_create(ta,gen_random_uuid(),u,'questions','c.csv','CSV file',10,'\x41'::bytea,1,1,0,0,false,'[]');
  -- stale previews are cleared by the next upload
  update import_jobs set created_at = now() - interval '25 hours' where id = (select id from import_jobs where file_name = 'c.csv');
  assert not exists (select 1 from fn_import_claim(ta,u,(select id from import_jobs where file_name = 'c.csv'))), 'stale job claimed';
  perform fn_import_create(ta,gen_random_uuid(),u,'questions','d.csv','CSV file',10,'\x41'::bytea,1,1,0,0,false,'[]');
  assert (select status from import_jobs where file_name = 'c.csv') = 'cancelled' and (select file_content from import_jobs where file_name='c.csv') is null;
  -- processing then fail
  declare jf uuid := gen_random_uuid(); begin
    perform fn_import_create(ta,jf,u,'questions','e.csv','CSV file',10,'\x41'::bytea,1,1,0,0,false,'[]');
    perform * from fn_import_claim(ta,u,jf);
    call sp_import_fail(ta,jf);
    assert (select status from fn_import_get(ta,u,jf)) = 'failed' and (select file_content from import_jobs where id=jf) is null;
  end;
  -- bad kind
  begin perform fn_import_create(ta,gen_random_uuid(),u,'bogus','x','x',1,null,0,0,0,0,false,'[]'); assert false; exception when check_violation then null; end;
  -- other institute sees nothing
  perform set_config('app.tenant_id', tb::text, true);
  assert (select count(*) from import_jobs) = 0 and (select count(*) from import_job_errors) = 0;
end $$;
\echo 'IMPORT OK'

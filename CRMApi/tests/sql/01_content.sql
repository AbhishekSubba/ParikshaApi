\set ON_ERROR_STOP on
\pset pager off
\set ta '00000000-0000-7000-8000-0000000000a1'
\set tb '00000000-0000-7000-8000-0000000000a2'

\echo '=== setup: two institutes (platform call)'
do $$
begin
  perform set_config('app.platform','on',true);
  perform 1 from fn_tenants_create('00000000-0000-7000-8000-0000000000a1','kota','Kota','Kota Pvt','trial','starter','i@k.in',null,'1 Rd',null,'Kota','08','324005',false,null,now()+interval '14 days','00000000-0000-7000-8000-0000000000b1','owner@kota.in','owner@kota.in','Kota Owner');
  perform 1 from fn_tenants_create('00000000-0000-7000-8000-0000000000a2','pune','Pune','Pune LLP','active','growth','i@p.in',null,'5 Rd',null,'Pune','27','411004',false,null,null,'00000000-0000-7000-8000-0000000000b2','head@pune.in','head@pune.in','Pune Head');
  perform fn_staff_create('00000000-0000-7000-8000-0000000000a1','00000000-0000-7000-8000-0000000000c1','t1@kota.in','t1@kota.in','Teacher One','Teacher','Physics');
  perform fn_staff_create('00000000-0000-7000-8000-0000000000a1','00000000-0000-7000-8000-0000000000c2','t2@kota.in','t2@kota.in','Teacher Two','Teacher','Maths');
end $$;

\echo '=== 1 seeding: 19 subjects per institute, topics exist, running again changes nothing'
do $$
declare s1 int; t1 int; s2 int; t2 int;
begin
  perform set_config('app.platform','on',true);
  select count(*) into s1 from subjects where tenant_id='00000000-0000-7000-8000-0000000000a1';
  select count(*) into t1 from topics where tenant_id='00000000-0000-7000-8000-0000000000a1';
  assert s1 = 19, 'subjects ' || s1;
  assert t1 > 100, 'topics ' || t1;
  call sp_taxonomy_seed_defaults('00000000-0000-7000-8000-0000000000a1');
  call sp_taxonomy_backfill();
  select count(*) into s2 from subjects where tenant_id='00000000-0000-7000-8000-0000000000a1';
  select count(*) into t2 from topics where tenant_id='00000000-0000-7000-8000-0000000000a1';
  assert s1 = s2 and t1 = t2, 'seed not idempotent';
  -- mock names used by the demo bank exist
  assert exists (select 1 from topics t join subjects s on s.id=t.subject_id where s.family='jee' and s.name='Physics' and t.name='Laws of Motion');
  assert exists (select 1 from topics t join subjects s on s.id=t.subject_id where s.family='jee' and s.name='Mathematics' and t.name='Quadratic Equations');
  assert exists (select 1 from topics t join subjects s on s.id=t.subject_id where s.family='ssc' and s.name='Quantitative aptitude' and t.name='Time, speed and distance');
end $$;

\echo '=== 1b backfill seeds an institute that has no subjects'
do $$
declare n int;
begin
  perform set_config('app.platform','on',true);
  insert into tenants (id, slug, name, legal_name, contact_email, address_line1, city, state_code, pincode)
  values ('00000000-0000-7000-8000-0000000000a3','bare-one','Bare','Bare','b@b.in','1','Delhi','07','110001');
  assert (select count(*) from subjects where tenant_id='00000000-0000-7000-8000-0000000000a3') = 0;
  call sp_taxonomy_backfill();
  select count(*) into n from subjects where tenant_id='00000000-0000-7000-8000-0000000000a3';
  assert n = 19, 'backfilled ' || n;
  -- tenants that already have subjects are not touched
  assert (select count(*) from subjects where tenant_id='00000000-0000-7000-8000-0000000000a1') = 19;
end $$;

\echo '=== 2 taxonomy list and resolve'
do $$
declare r record; n int;
begin
  perform set_config('app.tenant_id','00000000-0000-7000-8000-0000000000a1',true);
  select * into r from fn_taxonomy_list('00000000-0000-7000-8000-0000000000a1') limit 1;
  assert r.family = 'jee' and r.subject_name = 'Physics' and r.topic_name = 'Units and measurements', r::text;
  select count(*) into n from fn_taxonomy_resolve('00000000-0000-7000-8000-0000000000a1','jee','  physics ','laws of motion');
  assert n = 1;
  select * into r from fn_taxonomy_resolve('00000000-0000-7000-8000-0000000000a1','jee','Physics','Gravity');
  assert r.subject_id is not null and r.topic_id is null, 'topic should be null';
  select count(*) into n from fn_taxonomy_resolve('00000000-0000-7000-8000-0000000000a1','jee','Zoology','x');
  assert n = 0, 'Zoology is not a JEE subject';
  select count(*) into n from fn_taxonomy_resolve('00000000-0000-7000-8000-0000000000a2','jee','Physics','Laws of Motion');
  assert n = 0, 'other tenant name must not resolve through the wrong tenant id under RLS';
end $$;

\echo '=== 3 subject and topic create, duplicate, rename, remove'
do $$
declare sid uuid := '00000000-0000-7000-8000-0000000000e1'; tid uuid := '00000000-0000-7000-8000-0000000000e2'; r record; st text; cn text;
begin
  perform set_config('app.tenant_id','00000000-0000-7000-8000-0000000000a1',true);
  select * into r from fn_subjects_create('00000000-0000-7000-8000-0000000000a1', sid, 'jee', ' Biology ');
  assert r.name = 'Biology';
  begin
    perform fn_subjects_create('00000000-0000-7000-8000-0000000000a1','00000000-0000-7000-8000-0000000000e9','jee','biology');
    assert false, 'duplicate subject accepted';
  exception when unique_violation then get stacked diagnostics cn = constraint_name; assert cn = 'ux_subjects_name', cn;
  end;
  -- same name in another family is fine
  perform fn_subjects_create('00000000-0000-7000-8000-0000000000a1','00000000-0000-7000-8000-0000000000e8','neet','Biology');
  select * into r from fn_topics_create('00000000-0000-7000-8000-0000000000a1', tid, sid, 'Cells');
  assert r.name = 'Cells';
  begin
    perform fn_topics_create('00000000-0000-7000-8000-0000000000a1','00000000-0000-7000-8000-0000000000e7', sid, 'cells');
    assert false;
  exception when unique_violation then get stacked diagnostics cn = constraint_name; assert cn = 'ux_topics_name';
  end;
  -- topic on another institute's subject: no row
  perform set_config('app.tenant_id','00000000-0000-7000-8000-0000000000a2',true);
  assert not exists (select 1 from fn_topics_create('00000000-0000-7000-8000-0000000000a2','00000000-0000-7000-8000-0000000000e6', sid, 'Hack'));
  perform set_config('app.tenant_id','00000000-0000-7000-8000-0000000000a1',true);
  assert fn_topics_rename('00000000-0000-7000-8000-0000000000a1', tid, 'Cell biology');
  assert fn_subjects_rename('00000000-0000-7000-8000-0000000000a1', sid, 'Life science');
  assert not fn_topics_rename('00000000-0000-7000-8000-0000000000a1', '00000000-0000-7000-8000-0000000000ff', 'x');
  assert fn_topics_remove('00000000-0000-7000-8000-0000000000a1', tid);
  assert not fn_topics_remove('00000000-0000-7000-8000-0000000000a1', tid), 'second remove';
  assert fn_subjects_remove('00000000-0000-7000-8000-0000000000a1', sid);
  assert fn_topics_get_subject('00000000-0000-7000-8000-0000000000a1', tid) is null;
end $$;

\echo '=== 4 question create (single, published) and get'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  sid uuid; tid uuid; q uuid := '00000000-0000-7000-8000-000000000101'; r record; opts jsonb;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select subject_id, topic_id into sid, tid from fn_taxonomy_resolve(ta,'jee','Physics','Gravitation');
  opts := '[{"key":"A","html":"<p>a</p>","correct":false,"ord":1},{"key":"B","html":"<p>b</p>","correct":true,"ord":2},{"key":"C","html":"<p>c</p>","correct":false,"ord":3},{"key":"D","html":"<p>d</p>","correct":false,"ord":4}]';
  assert fn_question_create(ta,q,u,'jee',sid,tid,'single','medium','<p>A satellite of mass m</p>','A satellite of mass m',md5('x'),'<p>sol</p>',4,1,null,null,null,null,null,'published',opts,null,null,null,null,null) = q;
  select * into r from fn_question_get(ta,q);
  assert r.status='published' and r.subject_name='Physics' and r.topic_name='Gravitation' and r.marks_correct=4 and r.marks_lost=1;
  assert jsonb_array_length(r.options) = 4 and (r.options->1->>'correct')::boolean, r.options::text;
  assert r.created_by_name = 'Kota Owner', r.created_by_name;
  assert r.question_no >= 1;
  assert r.updated_on = (now() at time zone 'Asia/Kolkata')::date;
  assert (select count(*) from fn_question_counts(ta) c where c.total=1 and c.published=1 and c.draft=0) = 1;
end $$;

\echo '=== 5 constraints and invariants'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  sid uuid; tid uuid; sid2 uuid; tid2 uuid; nid uuid; cn text; q uuid;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select subject_id, topic_id into sid, tid from fn_taxonomy_resolve(ta,'jee','Physics','Gravitation');
  select subject_id, topic_id into sid2, tid2 from fn_taxonomy_resolve(ta,'jee','Chemistry','Chemical Bonding');
  -- family disagrees with subject
  begin
    perform fn_question_create(ta,gen_random_uuid(),u,'neet',sid,tid,'single','easy','s','s','h','',4,1,null,null,null,null,null,'draft','[]',null,null,null,null,null);
    assert false, 'family mismatch accepted';
  exception when foreign_key_violation then get stacked diagnostics cn = constraint_name; assert cn = 'fk_questions_subject', cn; end;
  -- topic from another subject
  begin
    perform fn_question_create(ta,gen_random_uuid(),u,'jee',sid,tid2,'single','easy','s','s','h','',4,1,null,null,null,null,null,'draft','[]',null,null,null,null,null);
    assert false, 'topic of another subject accepted';
  exception when foreign_key_violation then get stacked diagnostics cn = constraint_name; assert cn = 'fk_questions_topic', cn; end;
  -- published numerical without an answer
  begin
    perform fn_question_create(ta,gen_random_uuid(),u,'jee',sid,tid,'numerical','easy','s','s','h','',4,0,null,null,null,null,null,'published','[]',null,null,null,null,null);
    assert false;
  exception when check_violation then get stacked diagnostics cn = constraint_name; assert cn = 'ck_questions_numeric_published', cn; end;
  -- draft numerical without an answer is fine
  perform fn_question_create(ta,gen_random_uuid(),u,'jee',sid,tid,'numerical','easy','s','s','h','',4,0,null,null,null,null,null,'draft','[]',null,null,null,null,null);
  -- numeric answer on a single question
  begin
    perform fn_question_create(ta,gen_random_uuid(),u,'jee',sid,tid,'single','easy','s','s','h','',4,0,3.5,0,null,null,null,'draft','[]',null,null,null,null,null);
    assert false;
  exception when check_violation then get stacked diagnostics cn = constraint_name; assert cn = 'ck_questions_numeric_type', cn; end;
  -- figure needs https and alt text
  begin
    perform fn_question_create(ta,gen_random_uuid(),u,'jee',sid,tid,'single','easy','s','s','h','',4,0,null,null,'https://x.in/a.png','',null,'draft','[]',null,null,null,null,null);
    assert false;
  exception when check_violation then get stacked diagnostics cn = constraint_name; assert cn = 'ck_questions_figure', cn; end;
  begin
    perform fn_question_create(ta,gen_random_uuid(),u,'jee',sid,tid,'single','easy','s','s','h','',4,0,null,null,'http://x.in/a.png','alt',null,'draft','[]',null,null,null,null,null);
    assert false;
  exception when check_violation then null; end;
  -- bad marks
  begin
    perform fn_question_create(ta,gen_random_uuid(),u,'jee',sid,tid,'single','easy','s','s','h','',0,0,null,null,null,null,null,'draft','[]',null,null,null,null,null);
    assert false;
  exception when check_violation then get stacked diagnostics cn = constraint_name; assert cn = 'ck_questions_marks', cn; end;
  -- published single with two correct options -> PK011
  begin
    perform fn_question_create(ta,gen_random_uuid(),u,'jee',sid,tid,'single','easy','s','s','h','',4,0,null,null,null,null,null,'published',
      '[{"key":"A","html":"a","correct":true,"ord":1},{"key":"B","html":"b","correct":true,"ord":2}]',null,null,null,null,null);
    assert false;
  exception when sqlstate 'PK011' then null; end;
  -- published multiple with none correct -> PK011; with two correct ok
  begin
    perform fn_question_create(ta,gen_random_uuid(),u,'jee',sid,tid,'multiple','easy','s','s','h','',4,2,null,null,null,null,null,'published',
      '[{"key":"A","html":"a","correct":false,"ord":1},{"key":"B","html":"b","correct":false,"ord":2}]',null,null,null,null,null);
    assert false;
  exception when sqlstate 'PK011' then null; end;
  perform fn_question_create(ta,gen_random_uuid(),u,'jee',sid,tid,'multiple','easy','s','s','h','',4,2,null,null,null,null,null,'published',
      '[{"key":"A","html":"a","correct":true,"ord":1},{"key":"B","html":"b","correct":true,"ord":2}]',null,null,null,null,null);
  -- passage question needs a passage id: create path always makes one
  q := gen_random_uuid(); nid := gen_random_uuid();
  perform fn_question_create(ta,q,u,'jee',sid,tid,'passage','easy','s','s','h','',4,0,null,null,null,null,null,'draft','[]',nid,'Title','<p>body</p>',null,null);
  assert (select passage_id from questions where id=q) = nid;
  -- non-passage with a passage id is refused by the table check
  begin
    update questions set passage_id = nid where id = (select id from questions where type='single' limit 1);
    assert false;
  exception when check_violation then null; end;
  -- an unknown option key
  begin
    perform fn_question_create(ta,gen_random_uuid(),u,'jee',sid,tid,'single','easy','s','s','h','',4,0,null,null,null,null,null,'draft','[{"key":"Z","html":"a","correct":false,"ord":1}]',null,null,null,null,null);
    assert false;
  exception when check_violation then null; end;
end $$;

\echo '=== 6 update in place: options by key, type change, passage'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  q uuid := '00000000-0000-7000-8000-000000000101'; sid uuid; tid uuid; r record; ids_before uuid[]; ids_after uuid[]; pid uuid := gen_random_uuid();
begin
  perform set_config('app.tenant_id', ta::text, true);
  select subject_id, topic_id into sid, tid from fn_taxonomy_resolve(ta,'jee','Physics','Gravitation');
  select array_agg(id order by option_key) into ids_before from question_options where question_id = q;
  assert fn_question_update(ta,q,u,sid,tid,'single','hard','<p>New stem</p>','New stem',md5('y'),'<p>s2</p>',4,1,null,null,null,null,null,'published',
    '[{"key":"A","html":"<p>a2</p>","correct":false,"ord":1},{"key":"B","html":"<p>b</p>","correct":true,"ord":2},{"key":"C","html":"<p>c</p>","correct":false,"ord":3},{"key":"D","html":"<p>d</p>","correct":false,"ord":4}]',
    null,null,null);
  select array_agg(id order by option_key) into ids_after from question_options where question_id = q;
  assert ids_before = ids_after, 'option rows should be updated in place, not recreated';
  select * into r from fn_question_get(ta,q);
  assert r.difficulty='hard' and r.stem_html='<p>New stem</p>' and r.options->0->>'html' = '<p>a2</p>';
  -- switching the correct key
  assert fn_question_update(ta,q,u,sid,tid,'single','hard','<p>New stem</p>','New stem',md5('y'),'<p>s2</p>',4,1,null,null,null,null,null,'published',
    '[{"key":"A","html":"a","correct":true,"ord":1},{"key":"B","html":"b","correct":false,"ord":2},{"key":"C","html":"c","correct":false,"ord":3},{"key":"D","html":"d","correct":false,"ord":4}]',null,null,null);
  assert (select option_key from question_options where question_id=q and is_correct) = 'A';
  -- to passage: new passage row
  assert fn_question_update(ta,q,u,sid,tid,'passage','hard','<p>New stem</p>','New stem',md5('y'),'<p>s2</p>',4,1,null,null,null,null,null,'draft',
    '[{"key":"A","html":"a","correct":true,"ord":1},{"key":"B","html":"b","correct":false,"ord":2}]',pid,'Pt','<p>pb</p>');
  select * into r from fn_question_get(ta,q);
  assert r.type='passage' and r.passage_title='Pt' and r.passage_body_html='<p>pb</p>' and jsonb_array_length(r.options)=2;
  -- editing again updates the same passage
  assert fn_question_update(ta,q,u,sid,tid,'passage','hard','<p>New stem</p>','New stem',md5('y'),'<p>s2</p>',4,1,null,null,null,null,null,'draft',
    '[{"key":"A","html":"a","correct":true,"ord":1},{"key":"B","html":"b","correct":false,"ord":2}]',gen_random_uuid(),'Pt2','<p>pb2</p>');
  assert (select count(*) from passages where tenant_id=ta) = 2, 'one from earlier test + this one';
  assert (select title from passages where id=pid) = 'Pt2';
  -- to numerical: options removed, passage detached
  assert fn_question_update(ta,q,u,sid,tid,'numerical','hard','<p>New stem</p>','New stem',md5('y'),'<p>s2</p>',4,0,10.5,0.1,null,null,null,'published','[]',null,null,null);
  select * into r from fn_question_get(ta,q);
  assert r.type='numerical' and r.numeric_answer=10.5 and r.numeric_tolerance=0.1 and jsonb_array_length(r.options)=0 and r.passage_title is null;
  -- unknown id
  assert not fn_question_update(ta,gen_random_uuid(),u,sid,tid,'single','easy','s','s','h','',4,0,null,null,null,null,null,'draft','[]',null,null,null);
  -- back to single for the later tests
  assert fn_question_update(ta,q,u,sid,tid,'single','medium','<p>A satellite of mass m</p>','A satellite of mass m',md5('x'),'<p>sol</p>',4,1,null,null,null,null,null,'published',
    '[{"key":"A","html":"a","correct":false,"ord":1},{"key":"B","html":"b","correct":true,"ord":2},{"key":"C","html":"c","correct":false,"ord":3},{"key":"D","html":"d","correct":false,"ord":4}]',null,null,null);
end $$;

\echo '=== 7 list: filters, search, paging, totals'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  sid uuid; tid uuid; i int; r record; n int; st text;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select subject_id, topic_id into sid, tid from fn_taxonomy_resolve(ta,'jee','Physics','Laws of Motion');
  for i in 1..25 loop
    perform fn_question_create(ta,gen_random_uuid(),u,'jee',sid,tid,'single',(array['easy','medium','hard'])[1 + i % 3],
      '<p>Block number ' || i || ' on a smooth incline</p>','Block number ' || i || ' on a smooth incline',md5(i::text),'',4,1,null,null,null,null,null,
      case when i % 5 = 0 then 'draft' else 'published' end, '[{"key":"A","html":"a","correct":true,"ord":1},{"key":"B","html":"b","correct":false,"ord":2}]',null,null,null,null,null);
  end loop;
  select count(*), min(total_count) into n, st from fn_question_list(ta,null,null,null,null,null,null,null,0,10);
  assert n = 10 and st::bigint >= 27, n || ' ' || st;
  select min(total_count) into st from fn_question_list(ta,'jee','physics','LAWS OF MOTION',null,null,'published',null,0,100);
  assert st::int = 20, 'published laws of motion ' || st;
  select min(total_count) into st from fn_question_list(ta,null,null,null,null,'hard',null,null,0,100);
  assert st::int > 0;
  -- prefix search: "incl" matches "incline"; two words are ANDed
  select count(*) into n from fn_question_list(ta,null,null,null,null,null,null,'incl',0,100);
  assert n = 25, 'prefix ' || n;
  select count(*) into n from fn_question_list(ta,null,null,null,null,null,null,'block 7',0,100);
  assert n = 1, 'two words ' || n;
  select count(*) into n from fn_question_list(ta,null,null,null,null,null,null,'satellite',0,100);
  assert n = 1;
  -- search by question number, with and without Q-
  select question_no into st from questions where id = '00000000-0000-7000-8000-000000000101';
  select count(*) into n from fn_question_list(ta,null,null,null,null,null,null,'Q-' || st,0,100);
  assert n = 1, 'q- number';
  select count(*) into n from fn_question_list(ta,null,null,null,null,null,null,st,0,100);
  assert n >= 1, 'number';
  -- punctuation only, injection-looking text: no error, no rows
  select count(*) into n from fn_question_list(ta,null,null,null,null,null,null,'''); drop table users; --',0,100);
  select count(*) into n from fn_question_list(ta,null,null,null,null,null,null,'!!!',0,100);
  assert n = 0;
  -- the preview is cut with an ellipsis
  perform fn_question_create(ta,gen_random_uuid(),u,'jee',sid,tid,'single','easy',repeat('word ',60),repeat('word ',60),md5('long'),'',4,1,null,null,null,null,null,'draft','[]',null,null,null,null,null);
  select stem_preview into st from fn_question_list(ta,null,null,null,null,null,null,'word',0,1);
  assert length(st) = 148 and right(st,1) = '…', length(st);
  -- the page past the end has no rows
  select count(*) into n from fn_question_list(ta,null,null,null,null,null,null,null,1000,10);
  assert n = 0;
end $$;

\echo '=== 8 duplicate, archive, change topic'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  q uuid := '00000000-0000-7000-8000-000000000101'; c uuid := gen_random_uuid(); n int; r record; sids uuid[];
  pq uuid := gen_random_uuid(); sid uuid; tid uuid; pc uuid := gen_random_uuid();
begin
  perform set_config('app.tenant_id', ta::text, true);
  assert fn_question_duplicate(ta,u,array[q],array[c]) = 1;
  select * into r from fn_question_get(ta,c);
  assert r.status='draft' and jsonb_array_length(r.options)=4 and (r.options->1->>'correct')::boolean;
  assert (select copied_from_id from questions where id=c) = q;
  assert (select question_no from questions where id=c) <> (select question_no from questions where id=q);
  assert fn_question_duplicate(ta,u,array[gen_random_uuid()],array[gen_random_uuid()]) = 0, 'unknown id';
  -- passage shared by the copy
  select subject_id, topic_id into sid, tid from fn_taxonomy_resolve(ta,'jee','Physics','Gravitation');
  perform fn_question_create(ta,pq,u,'jee',sid,tid,'passage','easy','p','p','hp','',4,1,null,null,null,null,null,'draft','[{"key":"A","html":"a","correct":true,"ord":1},{"key":"B","html":"b","correct":false,"ord":2}]',gen_random_uuid(),'T','<p>b</p>',null,null);
  assert fn_question_duplicate(ta,u,array[pq],array[pc]) = 1;
  assert (select passage_id from questions where id=pq) = (select passage_id from questions where id=pc), 'copy should share the passage';
  begin
    perform fn_question_duplicate(ta,u,array[q],array[c,pc]);
    assert false;
  exception when sqlstate '22023' then null; end;
  -- change topic across families: one JEE and one NEET question
  declare qn uuid := gen_random_uuid(); ns uuid; nt uuid; begin
    select subject_id, topic_id into ns, nt from fn_taxonomy_resolve(ta,'neet','Physics','Gravitation');
    perform fn_question_create(ta,qn,u,'neet',ns,nt,'single','easy','n','n','hn','',4,1,null,null,null,null,null,'draft','[]',null,null,null,null,null);
    assert fn_question_change_topic(ta,u,array[q,qn],'Physics','Electrostatics') = 2;
    assert (select t.name from questions x join topics t on t.id=x.topic_id where x.id=qn) = 'Electrostatics';
    assert (select s.family from questions x join subjects s on s.id=x.subject_id where x.id=qn) = 'neet';
    -- a subject that does not exist for either family moves nothing
    assert fn_question_change_topic(ta,u,array[q,qn],'Botany','Photosynthesis') = 1, 'botany exists only in neet';
    assert fn_question_change_topic(ta,u,array[q],'Physics','No such topic') = 0;
    perform fn_question_change_topic(ta,u,array[q,qn],'Physics','Gravitation');
  end;
  select array_agg(x) into sids from fn_question_subject_ids(ta, array[q,pq,gen_random_uuid()]) x;
  assert cardinality(sids) = 1;
  assert fn_question_archive(ta,u,array[c,pc,gen_random_uuid()]) = 2;
  assert (select status from questions where id=c) = 'archived';
end $$;

\echo '=== 9 supersede: create with p_supersedes archives the old one in the same transaction'
do $$
declare
  ta uuid := '00000000-0000-7000-8000-0000000000a1'; u uuid := '00000000-0000-7000-8000-0000000000b1';
  q uuid := '00000000-0000-7000-8000-000000000101'; nq uuid := gen_random_uuid(); sid uuid; tid uuid;
begin
  perform set_config('app.tenant_id', ta::text, true);
  select subject_id, topic_id into sid, tid from fn_taxonomy_resolve(ta,'jee','Physics','Gravitation');
  perform fn_question_create(ta,nq,u,'jee',sid,tid,'single','medium','<p>x</p>','x','hx','',4,1,null,null,null,null,null,'published',
    '[{"key":"A","html":"a","correct":true,"ord":1},{"key":"B","html":"b","correct":false,"ord":2}]',null,null,null,q,q);
  assert (select status from questions where id=q) = 'archived';
  assert (select copied_from_id from questions where id=nq) = q;
  -- put it back for the lock test
  update questions set status='published' where id=q;
end $$;

\echo '=== 10 usage seam'
do $$
declare r record; ta uuid := '00000000-0000-7000-8000-0000000000a1';
begin
  perform set_config('app.tenant_id', ta::text, true);
  select * into r from fn_question_usage(ta,'00000000-0000-7000-8000-000000000101');
  assert r.used_in_tests = 0 and r.is_locked = false;
  assert not exists (select 1 from fn_question_usage(ta, gen_random_uuid()));
end $$;

\echo '=== 11 isolation (RLS) between institutes'
do $$
declare ta uuid := '00000000-0000-7000-8000-0000000000a1'; tb uuid := '00000000-0000-7000-8000-0000000000a2'; n int; sid uuid; tid uuid; ok boolean := false;
begin
  perform set_config('app.tenant_id', tb::text, true);
  assert not exists (select 1 from fn_question_get(tb,'00000000-0000-7000-8000-000000000101')), 'other institute reads question';
  assert not exists (select 1 from fn_question_get(ta,'00000000-0000-7000-8000-000000000101')), 'wrong tenant id under RLS';
  select count(*) into n from questions; assert n = 0, 'visible questions ' || n;
  select count(*) into n from fn_question_list(ta,null,null,null,null,null,null,null,0,100); assert n = 0;
  assert (select count(*) from fn_question_counts(tb) c where c.total = 0) = 1;
  select count(*) into n from subjects; assert n = 19, 'subjects visible ' || n;
  -- writing into the other institute is refused
  select s.id, t.id into sid, tid from subjects s join topics t on t.subject_id = s.id where s.tenant_id = tb limit 1;
  begin
    insert into questions (tenant_id, family, subject_id, topic_id, type, difficulty, default_marks) select ta, s.family, s.id, tid, 'single','easy',1 from subjects s where s.id=sid;
  exception when insufficient_privilege then ok := true; end;
  assert ok, 'cross-tenant insert allowed';
  assert fn_question_archive(tb,'00000000-0000-7000-8000-0000000000b2',array['00000000-0000-7000-8000-000000000101']::uuid[]) = 0;
  assert fn_question_change_topic(tb,'00000000-0000-7000-8000-0000000000b2',array['00000000-0000-7000-8000-000000000101']::uuid[],'Physics','Gravitation') = 0;
  assert fn_question_duplicate(tb,'00000000-0000-7000-8000-0000000000b2',array['00000000-0000-7000-8000-000000000101']::uuid[],array[gen_random_uuid()]) = 0;
end $$;

\echo '=== 12 privileges: no DELETE on questions, errors; no DDL'
do $$
declare ok int := 0;
begin
  perform set_config('app.platform','on',true);
  begin delete from questions; exception when insufficient_privilege then ok := ok + 1; end;
  begin delete from import_job_errors; exception when insufficient_privilege then ok := ok + 1; end;
  begin delete from import_jobs; exception when insufficient_privilege then ok := ok + 1; end;
  begin delete from subjects; exception when insufficient_privilege then ok := ok + 1; end;
  begin update import_job_errors set message = 'x'; exception when insufficient_privilege then ok := ok + 1; end;
  begin update exams set name = 'x'; exception when insufficient_privilege then ok := ok + 1; end;
  assert ok = 6, 'privilege checks passed: ' || ok;
  assert (select count(*) from exams) = 6;
end $$;

\echo '=== 13 teacher subjects'
do $$
declare ta uuid := '00000000-0000-7000-8000-0000000000a1'; t1 uuid := '00000000-0000-7000-8000-0000000000c1'; s1 uuid; s2 uuid; n int; allowed uuid[];
begin
  perform set_config('app.tenant_id', ta::text, true);
  assert fn_teacher_subjects_allowed(ta, t1) is null, 'no rows means unrestricted';
  select subject_id into s1 from fn_taxonomy_resolve(ta,'jee','Physics','x');
  select subject_id into s2 from fn_taxonomy_resolve(ta,'neet','Physics','x');
  select count(*) into n from fn_teacher_subjects_replace(ta, t1, array[s1, s2, gen_random_uuid()]);
  assert n = 2, 'unknown id ignored: ' || n;
  allowed := fn_teacher_subjects_allowed(ta, t1);
  assert cardinality(allowed) = 2;
  select count(*) into n from fn_teacher_subjects_replace(ta, t1, array[s1]);
  assert n = 1;
  select count(*) into n from fn_teacher_subjects_replace(ta, t1, array[]::uuid[]);
  assert n = 0 and fn_teacher_subjects_allowed(ta, t1) is null;
  -- removing a subject drops it from the list
  perform fn_teacher_subjects_replace(ta, t1, array[s1]);
  -- another institute's subject is never added
  select count(*) into n from fn_teacher_subjects_replace(ta, t1, (select array_agg(id) from subjects where tenant_id = '00000000-0000-7000-8000-0000000000a2'));
  assert n = 0;
end $$;
\echo 'ALL OK'

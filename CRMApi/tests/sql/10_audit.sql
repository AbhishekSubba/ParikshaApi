\set ON_ERROR_STOP on
\pset pager off
-- Module 8: the audit log. Rows are added with the actor's name, listed with filters and pages, never changed, and removed only by the platform's cleanup. Runs as the application role, after 01_content.sql .

\echo '=== 10.1 record and list'
do $$
declare
  owner_a uuid := '00000000-0000-7000-8000-0000000000b1'; teacher uuid := '00000000-0000-7000-8000-0000000000c1';
  rec uuid := '00000000-0000-7000-8000-000000000a01';
  r record; n integer; first_id uuid;
begin

  first_id := fn_audit_record(owner_a, 'Admin', 'admin-staff.create', 'admin-staff', null, 'POST', 'api/v1/admin/staff', 201, '203.0.113.7', 'Mozilla/5.0');
  assert first_id is not null;
  perform fn_audit_record(teacher, 'Teacher', 'admin-questions.update', 'admin-questions', rec, 'put', 'api/v1/admin/questions/{id}', 200, null, null);
  perform fn_audit_record(owner_a, 'Admin', 'admin-staff.update', 'admin-staff', teacher, 'PUT', 'api/v1/admin/staff/{id}', 200, '203.0.113.7', 'Mozilla/5.0');
  perform fn_audit_record(owner_a, 'Admin', 'crm-payments.export-ledger', 'crm-payments', null, 'GET', 'api/v1/crm/payments/export', 200, null, null);

  select * into r from fn_audit_list(null, null, null, null, null, null, 0, 20) where id = first_id;
  assert r.actor_name = 'Kota Owner', 'the name is looked up: ' || coalesce(r.actor_name, 'null');
  assert r.actor_role = 'Admin' and r.action = 'admin-staff.create' and r.method = 'POST' and r.status_code = 201;
  assert r.entity_type = 'admin-staff' and r.entity_id is null and r.ip = '203.0.113.7' and r.path = 'api/v1/admin/staff';
  assert r.total = 4, 'four rows in all: ' || r.total;

  -- newest first (now() does not move inside this block, so the order is tested with rows that carry their own time; the block is undone)
  begin
    insert into audit_logs (actor_name, actor_role, action, method, path, status_code, created_at)
    values ('T', 'Teacher', 'zz.middle', 'POST', 'p', 200, now() + interval '30 minutes'),
           ('T', 'Teacher', 'zz.newest', 'POST', 'p', 200, now() + interval '1 hour');
    assert (select string_agg(action, ',' order by created_at desc, id desc) from fn_audit_list(null, null, null, null, null, null, 0, 2)) = 'zz.newest,zz.middle', 'newest first';
    raise exception 'undo' using errcode = 'P0001';
  exception when raise_exception then null;
  end;

  -- filters
  assert (select count(*) from fn_audit_list(owner_a, null, null, null, null, null, 0, 20)) = 3, 'by person';
  assert (select count(*) from fn_audit_list(teacher, null, null, null, null, null, 0, 20)) = 1;
  assert (select count(*) from fn_audit_list(null, 'admin-staff', null, null, null, null, 0, 20)) = 2, 'an action starts with';
  assert (select count(*) from fn_audit_list(null, 'Admin-Staff.Up', null, null, null, null, 0, 20)) = 1, 'the filter ignores case';
  assert (select count(*) from fn_audit_list(null, 'staff', null, null, null, null, 0, 20)) = 0, 'it is a prefix, not a part';
  assert (select count(*) from fn_audit_list(null, null, 'admin-questions', null, null, null, 0, 20)) = 1, 'by kind of record';
  assert (select count(*) from fn_audit_list(null, null, null, rec, null, null, 0, 20)) = 1, 'by record';
  assert (select count(*) from fn_audit_list(null, null, null, null, now() - interval '1 minute', now() + interval '1 minute', 0, 20)) = 4, 'by time';
  assert (select count(*) from fn_audit_list(null, null, null, null, now() + interval '1 minute', null, 0, 20)) = 0, 'from is in the future';
  assert (select count(*) from fn_audit_list(null, null, null, null, null, now() - interval '1 minute', 0, 20)) = 0, 'to is before everything';
  assert (select count(*) from fn_audit_list(null, '   ', '', null, null, null, 0, 20)) = 4, 'blank filters are ignored';

  -- pages: the total is the same on every page
  select count(*), max(total) into n, r.total from fn_audit_list(null, null, null, null, null, null, 1, 2);
  assert n = 2 and r.total = 4, 'second page of two';
  assert (select count(*) from fn_audit_list(null, null, null, null, null, null, 4, 2)) = 0, 'past the end';
  assert (select count(*) from fn_audit_list(null, null, null, null, null, null, null, null)) = 4, 'no limit returns every row';
  assert (select entity_type from fn_audit_list(null, 'crm-payments', null, null, null, null, 0, 20)) = 'crm-payments';

  -- the method is stored in upper case and long text is cut, not refused
  assert (select method from fn_audit_list(teacher, null, null, null, null, null, 0, 20)) = 'PUT';
  perform fn_audit_record(owner_a, 'Admin', repeat('a', 300), repeat('b', 200), null, 'POST', repeat('/x', 400), 200, repeat('9', 90), repeat('u', 500));
  select * into r from fn_audit_list(null, repeat('a', 10), null, null, null, null, 0, 1);
  assert length(r.action) = 120 and length(r.entity_type) = 80 and length(r.path) = 300 and length(r.ip) = 45, 'long text is cut';
  assert (select length(user_agent) from audit_logs where id = r.id) = 200;

  -- an unknown person is still written down
  perform fn_audit_record(null, 'Student', 'x.y', null, null, 'POST', 'p', 200, null, null);
  assert (select actor_name from audit_logs where action = 'x.y') = 'Unknown';
end $$;

\echo '=== 10.2 nobody changes a row, and only the platform cleanup deletes one'
do $$
declare
  owner_a uuid := '00000000-0000-7000-8000-0000000000b1';
  failed boolean := false; deleted integer; before_count bigint;
begin
  select count(*) into before_count from audit_logs;
  assert before_count > 0;
  begin update audit_logs set action = 'x'; exception when insufficient_privilege then failed := true; end;
  assert failed, 'the application cannot update the log';

  -- and an ordinary call cannot delete: the delete policy is for the platform
  delete from audit_logs;
  get diagnostics deleted = row_count;
  assert deleted = 0, 'an ordinary delete removes nothing';
  assert (select count(*) from audit_logs) = before_count;

  -- bad values are refused by the table
  failed := false;
  begin
    perform fn_audit_record(owner_a, 'Admin', 'a.b', null, null, 'TRACE', 'p', 200, null, null);
  exception when check_violation then failed := true; end;
  assert failed, 'only the methods the API uses';
  failed := false;
  begin
    perform fn_audit_record(owner_a, 'Admin', 'a.b', null, null, 'POST', 'p', 99, null, null);
  exception when check_violation then failed := true; end;
  assert failed, 'a real status code';
  failed := false;
  begin
    perform fn_audit_record(owner_a, 'Admin', '', null, null, 'POST', 'p', 200, null, null);
  exception when check_violation then failed := true; end;
  assert failed, 'an action has a name';
end $$;

\echo '=== 10.3 the cleanup'
do $$
declare
  gone integer; before_count bigint;
begin
  perform set_config('app.platform', 'on', true);

  -- the cleanup: three old rows, one of them very old
  insert into audit_logs (actor_name, actor_role, action, method, path, status_code, created_at)
  values ('Old', 'Teacher', 'old.one', 'POST', 'p', 200, now() - interval '800 days'),
         ('Old', 'Teacher', 'old.two', 'POST', 'p', 200, now() - interval '801 days'),
         ('Old', 'Teacher', 'old.three', 'POST', 'p', 200, now() - interval '900 days');
  select count(*) into before_count from audit_logs;

  gone := fn_audit_cleanup(now() - interval '1000 days', 10);
  assert gone = 0, 'nothing is that old';
  gone := fn_audit_cleanup(now() - interval '700 days', 2);
  assert gone = 2, 'at most the limit: ' || gone;
  assert (select count(*) from audit_logs where action = 'old.three') = 0, 'the oldest go first';
  assert (select count(*) from audit_logs where action = 'old.two') = 0;
  gone := fn_audit_cleanup(now() - interval '700 days', 2);
  assert gone = 1, 'the last old row';
  assert (select count(*) from audit_logs) = before_count - 3, 'newer rows stay';
  assert fn_audit_cleanup(now() - interval '700 days', 2) = 0;

  perform set_config('app.platform', 'off', true);
  -- An ordinary call removes nothing, even for old rows.
  insert into audit_logs (actor_name, actor_role, action, method, path, status_code, created_at)
  values ('Old', 'Teacher', 'old.four', 'POST', 'p', 200, now() - interval '900 days');
  assert fn_audit_cleanup(now() - interval '700 days', 10) = 0, 'only a platform call can delete';
  assert (select count(*) from audit_logs where action = 'old.four') = 1;
end $$;

\echo 'AUDIT OK'

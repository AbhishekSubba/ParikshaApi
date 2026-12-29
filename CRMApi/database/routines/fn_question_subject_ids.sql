-- The distinct subjects of some questions, so the service can check a teacher's subjects before a bulk
-- change. Unknown ids and ids of other institutes are ignored.
select app_drop_routine('fn_question_subject_ids');

create function fn_question_subject_ids(p_tenant_id uuid, p_ids uuid[])
returns setof uuid
language sql
stable
as $$
    select distinct q.subject_id
    from questions q
    where q.tenant_id = p_tenant_id
      and q.deleted_at is null
      and q.id = any (coalesce(p_ids, array[]::uuid[]))
$$;

-- Finds the subject and topic a question names. Names are compared without regard to case.
-- Returns no row when the subject does not exist for that exam family. The topic columns are null
-- when the subject exists but the topic does not.
select app_drop_routine('fn_taxonomy_resolve');

create function fn_taxonomy_resolve(p_tenant_id uuid, p_family text, p_subject text, p_topic text)
returns table (
    subject_id uuid,
    subject_name text,
    topic_id uuid,
    topic_name text)
language sql
stable
as $$
    select s.id, s.name, t.id, t.name
    from subjects s
    left join topics t
           on t.subject_id = s.id
          and t.deleted_at is null
          and lower(t.name) = lower(btrim(p_topic))
    where s.tenant_id = p_tenant_id
      and s.family = p_family
      and s.deleted_at is null
      and lower(s.name) = lower(btrim(p_subject))
$$;

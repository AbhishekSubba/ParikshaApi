-- Moves questions to a subject and topic, matched by name inside each question's own exam family.
-- A question whose family has no such subject and topic is left alone. Returns how many were moved.
select app_drop_routine('fn_question_change_topic');

create function fn_question_change_topic(p_tenant_id uuid, p_user_id uuid, p_ids uuid[], p_subject text, p_topic text)
returns integer
language plpgsql
as $$
declare
    v_count integer;
begin
    update questions q
    set subject_id = s.id, topic_id = t.id, updated_by = p_user_id
    from subjects s
    join topics t on t.subject_id = s.id and t.deleted_at is null
    where q.tenant_id = p_tenant_id
      and q.deleted_at is null
      and q.id = any (coalesce(p_ids, array[]::uuid[]))
      and s.tenant_id = p_tenant_id
      and s.deleted_at is null
      and s.family = q.family
      and lower(s.name) = lower(btrim(p_subject))
      and lower(t.name) = lower(btrim(p_topic));

    get diagnostics v_count = row_count;
    return v_count;
end;
$$;

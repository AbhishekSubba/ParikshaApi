-- Which of these stem hashes already belong to a question of the institute. The import uses this to
-- skip a question that is already in the bank.
select app_drop_routine('fn_question_existing_hashes');

create function fn_question_existing_hashes(p_tenant_id uuid, p_hashes text[])
returns setof text
language sql
stable
as $$
    select distinct q.stem_hash
    from questions q
    where q.tenant_id = p_tenant_id
      and q.deleted_at is null
      and q.stem_hash <> ''
      and q.stem_hash = any (coalesce(p_hashes, array[]::text[]))
$$;

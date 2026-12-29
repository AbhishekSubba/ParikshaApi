-- The size of the whole bank, whatever filter is on.
select app_drop_routine('fn_question_counts');

create function fn_question_counts(p_tenant_id uuid)
returns table (total bigint, published bigint, draft bigint, archived bigint)
language sql
stable
as $$
    select count(*),
           count(*) filter (where q.status = 'published'),
           count(*) filter (where q.status = 'draft'),
           count(*) filter (where q.status = 'archived')
    from questions q
    where q.tenant_id = p_tenant_id
      and q.deleted_at is null
$$;

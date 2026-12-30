-- One page of anything the SuperAdmin can delete or bring back, newest first (deleted ones: last deleted first).
--   p_kind     people, tests, series, questions, batches, leads or coupons. Any other word returns nothing.
--   p_deleted  false for what is in use, true for what was deleted
-- title and detail are what the screen shows; tag is a role, a status or a stage. Visitors who never signed in are not listed.
select app_drop_routine('fn_platform_items');

create function fn_platform_items(
    p_tenant_id uuid,
    p_kind text,
    p_search text,
    p_deleted boolean,
    p_offset integer,
    p_limit integer)
returns table (id uuid, title text, detail text, tag text, created_at timestamptz, deleted_at timestamptz, total_count bigint)
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_search text := nullif(lower(btrim(p_search)), '');
begin
    return query
    with every as (
        select u.id, u.full_name as title, u.email as detail, u.role as tag, u.created_at, u.deleted_at
        from users u
        where p_kind = 'people' and u.tenant_id = p_tenant_id and u.role <> 'Guest'
        union all
        select t.id, t.name, coalesce(s.name, ''), fn_test_effective_status(t.status, t.opens_at, t.closes_at), t.created_at, t.deleted_at
        from tests t left join test_series s on s.id = t.series_id
        where p_kind = 'tests' and t.tenant_id = p_tenant_id
        union all
        select s.id, s.name, e.name, s.status, s.created_at, s.deleted_at
        from test_series s join exams e on e.id = s.exam_id
        where p_kind = 'series' and s.tenant_id = p_tenant_id
        union all
        select q.id, 'Q-' || q.question_no || ' ' || left(q.stem_text, 140), su.name || ' / ' || tp.name, q.status, q.created_at, q.deleted_at
        from questions q join subjects su on su.id = q.subject_id join topics tp on tp.id = q.topic_id
        where p_kind = 'questions' and q.tenant_id = p_tenant_id
        union all
        select b.id, b.name, b.schedule, b.family, b.created_at, b.deleted_at
        from batches b
        where p_kind = 'batches' and b.tenant_id = p_tenant_id
        union all
        select l.id, l.name, l.city, l.stage, l.created_at, l.deleted_at
        from leads l
        where p_kind = 'leads' and l.tenant_id = p_tenant_id
        union all
        select c.id, c.code, coalesce(s.name, ''), case when c.active then 'active' else 'off' end, c.created_at, c.deleted_at
        from series_coupons c left join test_series s on s.id = c.series_id
        where p_kind = 'coupons' and c.tenant_id = p_tenant_id
    )
    select e.id, e.title, e.detail, e.tag, e.created_at, e.deleted_at, count(*) over ()
    from every e
    where (e.deleted_at is not null) = coalesce(p_deleted, false)
      and (v_search is null or position(v_search in lower(e.title || ' ' || e.detail)) > 0)
    order by e.deleted_at desc nulls last, e.created_at desc, e.id
    offset greatest(coalesce(p_offset, 0), 0)
    limit greatest(coalesce(p_limit, 20), 1);
end;
$$;

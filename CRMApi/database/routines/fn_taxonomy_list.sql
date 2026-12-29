-- Every subject of the institute with its topics, one row per topic. A subject with no topics has one
-- row with null topic columns. The API groups the rows by exam family and subject.
select app_drop_routine('fn_taxonomy_list');

create function fn_taxonomy_list(p_tenant_id uuid)
returns table (
    family text,
    subject_id uuid,
    subject_name text,
    topic_id uuid,
    topic_name text)
language sql
stable
as $$
    select s.family, s.id, s.name, t.id, t.name
    from subjects s
    left join topics t on t.subject_id = s.id and t.deleted_at is null
    where s.tenant_id = p_tenant_id
      and s.deleted_at is null
    order by array_position(array['jee', 'neet', 'upsc', 'ssc', 'banking'], s.family),
             s.display_order, lower(s.name), s.id,
             t.display_order, lower(t.name), t.id
$$;

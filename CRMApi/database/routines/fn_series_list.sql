-- Series with the numbers the screens show. Filter by id, by slug, or leave both empty for all of them.
-- Counts include only tests that are scheduled, live or closed: drafts are not part of a series yet.
-- next_test_at is set once the series has started. starts_at is set until then.
select app_drop_routine('fn_series_list');

create function fn_series_list(p_id uuid, p_slug text, p_published_only boolean)
returns table (
    id uuid,
    slug text,
    name text,
    exam_code text,
    tagline text,
    description_html text,
    features text[],
    status text,
    price numeric,
    mrp numeric,
    validity_months integer,
    free_test_count integer,
    test_count integer,
    enrolled integer,
    languages text[],
    full_count integer,
    chapter_count integer,
    sectional_count integer,
    next_test_at timestamptz,
    starts_at timestamptz,
    kind text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select s.id,
           s.slug,
           s.name,
           e.code,
           s.tagline,
           s.description_html,
           s.features,
           s.status,
           s.price,
           s.mrp,
           s.validity_months::integer,
           (select count(*)::integer
            from fn_exam_free_tests(s.exam_id) f
            join tests ft on ft.id = f.test_id
            where ft.series_id = s.id),
           coalesce(a.test_count, 0)::integer,
           (select count(*)::integer
            from series_subscriptions u
            where u.series_id = s.id and u.status = 'active' and u.valid_until > now()),
           coalesce(a.languages, array[]::text[]),
           coalesce(a.full_count, 0)::integer,
           coalesce(a.chapter_count, 0)::integer,
           coalesce(a.sectional_count, 0)::integer,
           case when coalesce(a.opened_count, 0) > 0 then a.next_open else null end,
           case when coalesce(a.opened_count, 0) = 0 then a.first_open else null end,
           s.kind
    from test_series s
    join exams e on e.id = s.exam_id
    left join lateral (
        select count(*) as test_count,
               count(*) filter (where t.kind = 'full') as full_count,
               count(*) filter (where t.kind = 'chapter') as chapter_count,
               count(*) filter (where t.kind = 'sectional') as sectional_count,
               count(*) filter (where t.opens_at <= now()) as opened_count,
               min(t.opens_at) filter (where t.opens_at > now()) as next_open,
               min(t.opens_at) as first_open,
               (select coalesce(array_agg(distinct l order by l), array[]::text[])
                from tests t2
                cross join lateral unnest(t2.languages) as l
                where t2.series_id = s.id
                  and t2.deleted_at is null
                  and t2.status in ('scheduled', 'live', 'closed')) as languages
        from tests t
        where t.series_id = s.id
          and t.deleted_at is null
          and t.status in ('scheduled', 'live', 'closed')
    ) a on true
    where s.deleted_at is null
      and (p_id is null or s.id = p_id)
      and (p_slug is null or s.slug = p_slug)
      and (not coalesce(p_published_only, false) or s.status = 'published')
    order by s.display_order, s.created_at, s.id;
end;
$$;

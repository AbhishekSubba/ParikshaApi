-- One page of the institute's students for the admin's students table, with the filters of that screen.
--   p_status  active | invited | inactive (a disabled account) or null
--   p_sort    name | city | testsTaken | avgPercentile | lastActiveAt (anything else sorts by name)
--   p_limit   null returns every row (the CSV export)
-- total is the number of rows that match the filters, on every row of the page.
select app_drop_routine('fn_students_list');

create function fn_students_list(
    p_tenant_id uuid,
    p_batch_id uuid,
    p_series_id uuid,
    p_city text,
    p_status text,
    p_search text,
    p_sort text,
    p_descending boolean,
    p_offset integer,
    p_limit integer)
returns table (
    total bigint,
    id uuid,
    full_name text,
    email text,
    phone text,
    city text,
    batch_id uuid,
    batch_name text,
    series_names text[],
    tests_taken integer,
    avg_percentile numeric,
    last_active_at timestamptz,
    status text)
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_order text;
begin
    v_order := case p_sort
        when 'name' then 'lower(f.full_name)'
        when 'city' then 'lower(f.city)'
        when 'testsTaken' then 'f.tests_taken'
        when 'avgPercentile' then 'f.avg_percentile'
        when 'lastActiveAt' then 'f.last_active_at'
        else 'lower(f.full_name)'
    end;

    return query execute format($q$
        with f as (
            select u.id,
                   u.full_name,
                   u.email,
                   coalesce(u.phone, '') as phone,
                   coalesce(sp.city, '') as city,
                   bm.batch_id,
                   bm.batch_name,
                   coalesce((select array_agg(ts.name order by ts.name)
                             from series_subscriptions ss
                             join test_series ts on ts.id = ss.series_id
                             where ss.student_id = u.id and ss.status = 'active'), array[]::text[]) as series_names,
                   (select count(distinct a.test_id)::integer
                    from attempts a where a.student_id = u.id and a.status = 'submitted') as tests_taken,
                   (select round(avg(x.p), 1)
                    from attempt_results r
                    cross join lateral (
                        select 100.0 * (count(*) filter (where o.score <= r.score) + 1) / (count(*) + 1) as p
                        from attempt_results o
                        where o.test_id = r.test_id and o.is_ranked and o.attempt_id <> r.attempt_id
                    ) x
                    where r.student_id = u.id and r.is_ranked) as avg_percentile,
                   u.last_login_at as last_active_at,
                   case u.status when 'disabled' then 'inactive' else u.status end as status
            from users u
            left join student_profiles sp on sp.user_id = u.id
            left join lateral (
                select m.batch_id, b.name as batch_name
                from batch_students m
                join batches b on b.id = m.batch_id and b.deleted_at is null
                where m.student_id = u.id and m.left_on is null
                limit 1) bm on true
            where u.tenant_id = $1 and u.role = 'Student' and u.deleted_at is null
              and ($2::uuid is null or bm.batch_id = $2)
              and ($3::uuid is null or exists (select 1 from series_subscriptions ss
                                               where ss.student_id = u.id and ss.series_id = $3 and ss.status = 'active'))
              and ($4::text is null or lower(btrim(coalesce(sp.city, ''))) = lower(btrim($4)))
              and ($5::text is null or (case u.status when 'disabled' then 'inactive' else u.status end) = $5)
              and ($6::text is null or position(lower($6) in lower(u.full_name)) > 0 or position(lower($6) in lower(u.email)) > 0)
        )
        select count(*) over (), f.id, f.full_name, f.email, f.phone, f.city, f.batch_id, f.batch_name,
               f.series_names, f.tests_taken, f.avg_percentile, f.last_active_at, f.status
        from f
        order by %s %s nulls last, lower(f.full_name), f.id
        offset $7 limit $8
        $q$, v_order, case when coalesce(p_descending, false) then 'desc' else 'asc' end)
    using p_tenant_id, p_batch_id, p_series_id, nullif(btrim(p_city), ''), nullif(btrim(p_status), ''),
          nullif(btrim(p_search), ''), greatest(coalesce(p_offset, 0), 0), p_limit;
end;
$$;

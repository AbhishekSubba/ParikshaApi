-- One page of tests. Live tests come first, then what is coming up (by date, undated drafts last), then
-- finished tests with the newest first. p_status 'ended' means closed or archived, 'to-check' a draft waiting for an Admin and
-- 'approved' a draft that may go live. p_exam_year keeps the tests made from the papers of that year. total_count is the
-- number of tests that match, not the number on the page.
select app_drop_routine('fn_tests_list');

create function fn_tests_list(
    p_tenant_id uuid,
    p_status text,
    p_series_id uuid,
    p_search text,
    p_offset integer,
    p_limit integer,
    p_exam_year integer default null)
returns table (
    id uuid,
    name text,
    series_id uuid,
    series_name text,
    exam_code text,
    status text,
    opens_at timestamptz,
    duration_minutes integer,
    total_questions integer,
    added_questions integer,
    registered integer,
    updated_by_name text,
    total_count bigint,
    review_status text,
    exam_year integer,
    paper_no integer)
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_search text := nullif(lower(btrim(p_search)), '');
begin
    return query
    with base as (
        select t.id,
               t.name,
               t.series_id,
               s.name as series_name,
               e.code as exam_code,
               fn_test_effective_status(t.status, t.opens_at, t.closes_at) as eff,
               t.opens_at,
               t.duration_minutes::integer as duration_minutes,
               t.question_count::integer as total_questions,
               (select count(*)::integer from test_questions tq where tq.test_id = t.id) as added_questions,
               fn_test_registered_count(t.id) as registered,
               coalesce(u.full_name, '') as updated_by_name,
               t.review_status,
               t.exam_year::integer as exam_year,
               t.paper_no::integer as paper_no
        from tests t
        join exams e on e.id = t.exam_id
        left join test_series s on s.id = t.series_id
        left join users u on u.id = coalesce(t.updated_by, t.created_by)
        where t.tenant_id = p_tenant_id
          and t.deleted_at is null
          and (p_series_id is null or t.series_id = p_series_id)
          and (p_exam_year is null or t.exam_year = p_exam_year)
          and (v_search is null or position(v_search in lower(t.name)) > 0)
    ),
    filtered as (
        select b.*
        from base b
        where p_status is null
           or (p_status = 'ended' and b.eff in ('closed', 'archived'))
           or (p_status = 'to-check' and b.eff = 'draft' and b.review_status = 'submitted')
           or (p_status = 'approved' and b.eff = 'draft' and b.review_status = 'approved')
           or b.eff = p_status
    )
    select f.id, f.name, f.series_id, f.series_name, f.exam_code, f.eff, f.opens_at, f.duration_minutes,
           f.total_questions, f.added_questions, f.registered, f.updated_by_name,
           count(*) over (),
           f.review_status,
           f.exam_year,
           f.paper_no
    from filtered f
    order by case f.eff when 'live' then 0 when 'closed' then 2 when 'archived' then 2 else 1 end,
             case when f.eff in ('closed', 'archived') then f.opens_at end desc nulls last,
             case when f.eff not in ('closed', 'archived') then f.opens_at end asc nulls last,
             f.id
    offset greatest(coalesce(p_offset, 0), 0)
    limit greatest(coalesce(p_limit, 10), 1);
end;
$$;

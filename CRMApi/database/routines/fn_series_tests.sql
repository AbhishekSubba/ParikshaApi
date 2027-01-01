-- The tests of a series for its public page, by opening date. Drafts are left out.
select app_drop_routine('fn_series_tests');

create function fn_series_tests(p_series_id uuid)
returns table (
    id uuid,
    name text,
    kind text,
    opens_at timestamptz,
    question_count integer,
    duration_minutes integer,
    closes_at timestamptz,
    exam_year integer,
    paper_no integer,
    is_free boolean)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select t.id, t.name, t.kind, t.opens_at, t.question_count::integer, t.duration_minutes::integer, t.closes_at,
           t.exam_year::integer, t.paper_no::integer,
           f.test_id is not null
    from tests t
    left join fn_exam_free_tests((select s.exam_id from test_series s where s.id = p_series_id)) f on f.test_id = t.id
    where t.series_id = p_series_id
      and t.deleted_at is null
      and t.status in ('scheduled', 'live', 'closed')
    order by t.opens_at, t.name, t.id;
end;
$$;

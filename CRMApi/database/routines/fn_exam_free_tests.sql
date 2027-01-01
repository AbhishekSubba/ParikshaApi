-- The free tests of one exam: the first exams.free_test_count tests, by opening date, of its published test series. A test open only to
-- batches does not count. Previous-year papers are free anyway and are not counted.
select app_drop_routine('fn_exam_free_tests');

create function fn_exam_free_tests(p_exam_id uuid)
returns table (test_id uuid)
language sql
stable
as $$
    select t.id
    from tests t
    join test_series s on s.id = t.series_id
    where s.exam_id = p_exam_id
      and s.kind = 'test-series'
      and s.status = 'published'
      and s.deleted_at is null
      and t.deleted_at is null
      and t.status in ('scheduled', 'live', 'closed')
      and t.access_mode <> 'batches'
    order by t.opens_at, t.name, t.id
    limit (select e.free_test_count from exams e where e.id = p_exam_id)
$$;

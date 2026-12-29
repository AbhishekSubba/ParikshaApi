-- The batches of an institute with their numbers, newest start first. Pass a batch id for one batch.
--   seats_filled    students in the batch now
--   avg_attendance  0 to 100: of the finished tests open to the batch, how many each student that was in the batch
--                   at the time took (one decimal)
--   avg_percentile  the average percentile of the students' first attempts (one decimal; 0 when nobody has one)
select app_drop_routine('fn_batches_list');

create function fn_batches_list(p_tenant_id uuid, p_id uuid)
returns table (
    id uuid,
    name text,
    family text,
    schedule text,
    teacher_name text,
    seats integer,
    seats_filled integer,
    fee_per_student numeric,
    starts_on date,
    avg_attendance numeric,
    avg_percentile numeric)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select b.id, b.name, b.family, b.schedule, b.teacher_name, b.seats,
           (select count(*)::integer from batch_students m where m.batch_id = b.id and m.left_on is null),
           b.fee_per_student, b.starts_on,
           coalesce(att.pct, 0),
           coalesce(pc.average, 0)
    from batches b
    left join lateral (
        select round(100.0 * count(*) filter (where taken.found) / nullif(count(*), 0), 1) as pct
        from (
            select t.id as test_id, (t.opens_at at time zone 'Asia/Kolkata')::date as held_on
            from tests t
            where t.tenant_id = b.tenant_id
              and t.deleted_at is null
              and fn_test_effective_status(t.status, t.opens_at, t.closes_at) in ('closed', 'archived')
              and (exists (select 1 from test_batches tb where tb.test_id = t.id and tb.batch_id = b.id)
                   or exists (select 1 from batch_series bs where bs.series_id = t.series_id and bs.batch_id = b.id))
        ) bt
        join batch_students m
          on m.batch_id = b.id
         and m.joined_on <= bt.held_on
         and (m.left_on is null or m.left_on >= bt.held_on)
        cross join lateral (
            select exists (select 1 from attempts a
                           where a.test_id = bt.test_id and a.student_id = m.student_id and a.status = 'submitted') as found
        ) taken
    ) att on true
    left join lateral (
        select round(avg(x.p), 1) as average
        from batch_students m
        join attempt_results r on r.student_id = m.student_id and r.tenant_id = b.tenant_id and r.is_ranked
        cross join lateral (
            select 100.0 * (count(*) filter (where o.score <= r.score) + 1) / (count(*) + 1) as p
            from attempt_results o
            where o.test_id = r.test_id and o.is_ranked and o.attempt_id <> r.attempt_id
        ) x
        where m.batch_id = b.id and m.left_on is null
    ) pc on true
    where b.tenant_id = p_tenant_id
      and b.deleted_at is null
      and (p_id is null or b.id = p_id)
    order by b.starts_on desc, lower(b.name), b.id;
end;
$$;

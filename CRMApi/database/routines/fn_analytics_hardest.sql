-- The questions of a test that the fewest students got right, hardest first. correct_percent is the share of the
-- students who took the test (not just of those who tried the question), so a skipped question counts against it.
-- number is the question's place in the test as the author ordered it. A question nobody was scored on is left out.
select app_drop_routine('fn_analytics_hardest');

create function fn_analytics_hardest(p_tenant_id uuid, p_test_id uuid, p_batch_id uuid, p_limit integer)
returns table (
    question_id uuid,
    number integer,
    stem_short text,
    subject text,
    topic text,
    correct_percent numeric,
    average_time_seconds integer)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    with placed as (
        select tq.question_id,
               (row_number() over (order by ts.display_order, tq.display_order, tq.question_id))::integer as place
        from test_questions tq
        join test_sections ts on ts.id = tq.section_id
        where tq.tenant_id = p_tenant_id and tq.test_id = p_test_id
    ),
    stats as (
        select qr.question_id,
               count(*) as taken,
               count(*) filter (where qr.outcome = 'correct') as right_count,
               avg(qr.time_seconds) filter (where qr.time_seconds > 0) as seconds
        from attempt_question_results qr
        join attempt_results r on r.attempt_id = qr.attempt_id
        where r.tenant_id = p_tenant_id
          and r.test_id = p_test_id
          and r.is_ranked
          and (p_batch_id is null
               or r.student_id in (select b.student_id from fn_batch_students(p_tenant_id, p_batch_id) b))
        group by qr.question_id
    )
    select p.question_id,
           p.place,
           left(q.stem_text, 90),
           su.name,
           tp.name,
           round(100.0 * s.right_count / s.taken, 1),
           coalesce(round(s.seconds)::integer, 0)
    from placed p
    join stats s on s.question_id = p.question_id
    join questions q on q.id = p.question_id
    join subjects su on su.id = q.subject_id
    join topics tp on tp.id = q.topic_id
    order by round(100.0 * s.right_count / s.taken, 1), p.place
    limit greatest(coalesce(p_limit, 8), 1);
end;
$$;

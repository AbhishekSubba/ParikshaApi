-- Saves the score of a submitted attempt, or replaces it when the attempt is scored again (a corrected answer
-- key). The three JSON arguments are what the scoring in C# worked out:
--   p_summary   {"score":..,"maxScore":..,"marksGained":..,"marksLost":..,"totalQuestions":..,"attempted":..,
--                "correct":..,"partial":..,"wrong":..,"skipped":..,"accuracy":..}
--   p_sections  [{"sectionId":..,"score":..,"maxScore":..,"correct":..,"partial":..,"wrong":..,"skipped":..,"timeSeconds":..}]
--   p_questions [{"questionId":..,"sectionId":..,"outcome":"correct","marks":4,"counted":true,"timeSeconds":30,
--                 "selectedKeys":["A"],"numericText":""}]
-- The time taken is the time between the start and the submit, worked out here, not sent.
-- is_ranked says whether this is the student's FIRST submitted attempt on the test, the one that counts for ranks. It is never
-- true for a visitor who has not signed in.
--
-- code is ok, not_found or not_submitted.
select app_drop_routine('fn_results_save');

create function fn_results_save(
    p_tenant_id uuid,
    p_attempt_id uuid,
    p_summary jsonb,
    p_sections jsonb,
    p_questions jsonb,
    p_now timestamptz)
returns table (code text, is_ranked boolean, test_id uuid, student_id uuid)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_attempt attempts%rowtype;
    v_ranked boolean;
    v_time integer;
begin
    select * into v_attempt
    from attempts a
    where a.id = p_attempt_id and a.tenant_id = p_tenant_id
    for update;

    if not found then
        return query select 'not_found'::text, false, null::uuid, null::uuid;
        return;
    end if;

    if v_attempt.status <> 'submitted' then
        return query select 'not_submitted'::text, false, v_attempt.test_id, v_attempt.student_id;
        return;
    end if;

    v_ranked := v_attempt.attempt_no = (select min(a.attempt_no)
                                        from attempts a
                                        where a.test_id = v_attempt.test_id
                                          and a.student_id = v_attempt.student_id
                                          and a.status = 'submitted')
                -- A visitor who has not signed in sees a rank, but does not take a place from a student.
                and not exists (select 1 from users g where g.id = v_attempt.student_id and g.role = 'Guest');
    v_time := greatest(0, extract(epoch from (v_attempt.submitted_at - v_attempt.started_at))::integer);

    insert into attempt_results as r (
        attempt_id, tenant_id, test_id, student_id, attempt_no, is_ranked, score, max_score, marks_gained,
        marks_lost, total_questions, attempted, correct, partial, wrong, skipped, accuracy, time_taken_seconds,
        submitted_at, scored_at)
    select p_attempt_id, p_tenant_id, v_attempt.test_id, v_attempt.student_id, v_attempt.attempt_no, v_ranked,
           s.score, s."maxScore", s."marksGained", s."marksLost", s."totalQuestions", s.attempted, s.correct,
           s.partial, s.wrong, s.skipped, s.accuracy, v_time, v_attempt.submitted_at, p_now
    from jsonb_to_record(p_summary) as s(score numeric, "maxScore" numeric, "marksGained" numeric,
                                         "marksLost" numeric, "totalQuestions" integer, attempted integer,
                                         correct integer, partial integer, wrong integer, skipped integer,
                                         accuracy numeric)
    on conflict (attempt_id) do update
        set is_ranked = excluded.is_ranked,
            score = excluded.score,
            max_score = excluded.max_score,
            marks_gained = excluded.marks_gained,
            marks_lost = excluded.marks_lost,
            total_questions = excluded.total_questions,
            attempted = excluded.attempted,
            correct = excluded.correct,
            partial = excluded.partial,
            wrong = excluded.wrong,
            skipped = excluded.skipped,
            accuracy = excluded.accuracy,
            time_taken_seconds = excluded.time_taken_seconds,
            rescored_at = p_now;

    delete from attempt_section_results where attempt_id = p_attempt_id;
    insert into attempt_section_results (attempt_id, section_id, tenant_id, score, max_score, correct, partial,
                                         wrong, skipped, time_seconds)
    select p_attempt_id, x."sectionId", p_tenant_id, x.score, x."maxScore", x.correct, x.partial, x.wrong,
           x.skipped, x."timeSeconds"
    from jsonb_to_recordset(p_sections) as x("sectionId" uuid, score numeric, "maxScore" numeric, correct integer,
                                             partial integer, wrong integer, skipped integer, "timeSeconds" integer);

    delete from attempt_question_results where attempt_id = p_attempt_id;
    insert into attempt_question_results (attempt_id, question_id, tenant_id, test_id, section_id, outcome, marks,
                                          counted, time_seconds, selected_keys, numeric_text)
    select p_attempt_id, x."questionId", p_tenant_id, v_attempt.test_id, x."sectionId", x.outcome, x.marks,
           coalesce(x.counted, true), coalesce(x."timeSeconds", 0), coalesce(x."selectedKeys", '{}'),
           coalesce(x."numericText", '')
    from jsonb_to_recordset(p_questions) as x("questionId" uuid, "sectionId" uuid, outcome text, marks numeric,
                                              counted boolean, "timeSeconds" integer, "selectedKeys" text[],
                                              "numericText" text);

    return query select 'ok'::text, v_ranked, v_attempt.test_id, v_attempt.student_id;
end;
$$;

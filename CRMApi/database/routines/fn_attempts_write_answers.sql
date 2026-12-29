-- Writes a batch of answers to a running attempt. Used by save and by submit. It does not check the
-- attempt's state: the caller has already locked the attempt row and checked it.
--
-- p_answers is a JSON array of
--   {"questionId":"...","selectedKeys":["A"],"numericText":"","status":"answered","timeSpentSeconds":12,"seq":7}
-- If a question appears twice, the later one in the array counts. "seq" is optional: a save whose seq is
-- lower than the one stored is dropped, so a slow request cannot undo a newer one. A save with no seq, or
-- over a row with no seq, simply overwrites. Time spent only ever grows.
--
-- Returns 'ok', or 'unknown_question' when any question is not on this test. Nothing is written then.
select app_drop_routine('fn_attempts_write_answers');

create function fn_attempts_write_answers(
    p_tenant_id uuid,
    p_attempt_id uuid,
    p_test_id uuid,
    p_answers jsonb)
returns text
language plpgsql
as $$
#variable_conflict use_column
begin
    if p_answers is null or jsonb_typeof(p_answers) <> 'array' or jsonb_array_length(p_answers) = 0 then
        return 'ok';
    end if;

    if exists (select 1
               from jsonb_array_elements(p_answers) as e(j),
                    jsonb_to_record(e.j) as a("questionId" uuid)
               where not exists (select 1 from test_questions tq
                                 where tq.test_id = p_test_id and tq.question_id = a."questionId")) then
        return 'unknown_question';
    end if;

    insert into attempt_answers as x (attempt_id, question_id, tenant_id, selected_keys, numeric_text,
                                      status, time_spent_seconds, client_seq)
    select p_attempt_id,
           w.question_id,
           p_tenant_id,
           w.selected_keys,
           w.numeric_text,
           w.status,
           w.time_spent_seconds,
           w.seq
    from (select distinct on (a."questionId")
                 a."questionId" as question_id,
                 coalesce(a."selectedKeys", '{}') as selected_keys,
                 coalesce(a."numericText", '') as numeric_text,
                 coalesce(a.status, 'not-visited') as status,
                 coalesce(a."timeSpentSeconds", 0) as time_spent_seconds,
                 a.seq as seq
          from jsonb_array_elements(p_answers) with ordinality as e(j, ord),
               jsonb_to_record(e.j) as a("questionId" uuid, "selectedKeys" text[], "numericText" text,
                                         status text, "timeSpentSeconds" integer, seq bigint)
          order by a."questionId", e.ord desc) w
    on conflict (attempt_id, question_id) do update
        set selected_keys = excluded.selected_keys,
            numeric_text = excluded.numeric_text,
            status = excluded.status,
            time_spent_seconds = greatest(x.time_spent_seconds, excluded.time_spent_seconds),
            client_seq = coalesce(excluded.client_seq, x.client_seq)
        where excluded.client_seq is null or x.client_seq is null or excluded.client_seq > x.client_seq;

    return 'ok';
end;
$$;

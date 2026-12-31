-- Corrects the answer key of a question that students have already answered, on purpose and on the record.
--
-- The key of such a question is locked (PK010), because changing it changes results. This routine is the one way
-- through: it switches the lock off for its own transaction only, changes the correct options (or the numeric
-- answer and tolerance), and writes a row to question_key_corrections with the old and the new key and the reason.
-- p_alternate_answers (the other accepted answers) and p_marks_to_all (a dropped question: everyone gets the marks) change too when they
-- are given; null keeps them. With one of them given, the main answer may be left out and stays as it is.
-- p_solution_html replaces the solution in the same step, so students never read a solution that names the old answer; null keeps it. A new
-- solution alone is no correction: the question editor saves that.
-- It changes nothing else: not the type, not the marks, not the wording. The caller then scores the affected
-- attempts again (fn_results_rescore_targets lists them).
--
-- code:
--   ok            corrected; correction_id and attempts_to_rescore are filled in
--   not_found     no such question in this institute
--   not_locked    nobody has attempted it yet, so the editor can change it directly
--   invalid_keys  the keys are not options of the question, or there are too many or too few for its type
--   no_change     the key is already as asked
select app_drop_routine('fn_questions_correct_key');

create function fn_questions_correct_key(
    p_question_id uuid,
    p_user_id uuid,
    p_correct_keys text[],
    p_numeric_answer double precision,
    p_numeric_tolerance double precision,
    p_reason text,
    p_now timestamptz,
    p_alternate_answers jsonb default null,
    p_marks_to_all boolean default null,
    p_solution_html text default null)
returns table (code text, correction_id uuid, attempts_to_rescore integer)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_type text;
    v_old_numeric double precision;
    v_old_tolerance double precision;
    v_old_keys text[];
    v_all_keys text[];
    v_new_keys text[];
    v_new_tolerance double precision;
    v_new_numeric double precision;
    v_old_alternates jsonb;
    v_new_alternates jsonb;
    v_old_to_all boolean;
    v_new_to_all boolean;
    v_keep_main boolean;
    v_id uuid;
    v_count integer;
begin
    select q.type, q.numeric_answer, q.numeric_tolerance, q.alternate_answers, q.marks_to_all
    into v_type, v_old_numeric, v_old_tolerance, v_old_alternates, v_old_to_all
    from questions q
    where q.id = p_question_id and q.deleted_at is null
    for update;

    if not found then
        return query select 'not_found'::text, null::uuid, 0;
        return;
    end if;

    if not fn_question_is_locked(p_question_id) then
        return query select 'not_locked'::text, null::uuid, 0;
        return;
    end if;

    select coalesce(array_agg(o.option_key order by o.option_key) filter (where o.is_correct), '{}'),
           coalesce(array_agg(o.option_key order by o.option_key), '{}')
    into v_old_keys, v_all_keys
    from question_options o
    where o.question_id = p_question_id;

    v_new_alternates := coalesce(p_alternate_answers, v_old_alternates);
    v_new_to_all := coalesce(p_marks_to_all, v_old_to_all);
    v_keep_main := (p_alternate_answers is not null or p_marks_to_all is not null)
                   and p_numeric_answer is null
                   and p_numeric_tolerance is null
                   and coalesce(cardinality(p_correct_keys), 0) = 0;

    if v_type = 'numerical' then
        v_new_keys := '{}';
        v_new_numeric := case when v_keep_main then v_old_numeric else p_numeric_answer end;
        v_new_tolerance := coalesce(p_numeric_tolerance, v_old_tolerance);
        if v_new_numeric is null
           or abs(v_new_numeric) >= 1e300
           or (v_new_tolerance is not null and (v_new_tolerance < 0 or v_new_tolerance >= 1e300)) then
            return query select 'invalid_keys'::text, null::uuid, 0;
            return;
        end if;
    else
        select coalesce(array_agg(distinct k order by k), '{}')
        into v_new_keys
        from unnest(case when v_keep_main then v_old_keys else coalesce(p_correct_keys, '{}') end) as k;

        if cardinality(v_new_keys) = 0
           or (not v_keep_main and cardinality(v_new_keys) <> cardinality(coalesce(p_correct_keys, '{}')))
           or (v_type <> 'multiple' and cardinality(v_new_keys) <> 1)
           or not (v_new_keys <@ v_all_keys) then
            return query select 'invalid_keys'::text, null::uuid, 0;
            return;
        end if;
    end if;

    if not fn_question_alternates_valid(v_type, v_new_alternates, v_all_keys) then
        return query select 'invalid_keys'::text, null::uuid, 0;
        return;
    end if;

    if v_new_keys = v_old_keys
       and (v_type <> 'numerical'
            or (v_new_numeric is not distinct from v_old_numeric and v_new_tolerance is not distinct from v_old_tolerance))
       and v_new_alternates = v_old_alternates
       and v_new_to_all = v_old_to_all then
        return query select 'no_change'::text, null::uuid, 0;
        return;
    end if;

    perform set_config('app.key_correction', 'on', true);

    if v_type = 'numerical' then
        update questions
        set numeric_answer = v_new_numeric,
            numeric_tolerance = v_new_tolerance,
            alternate_answers = v_new_alternates,
            marks_to_all = v_new_to_all,
            solution_html = coalesce(p_solution_html, solution_html),
            updated_by = p_user_id
        where id = p_question_id;
    else
        update question_options o
        set is_correct = (o.option_key = any (v_new_keys))
        where o.question_id = p_question_id
          and o.is_correct is distinct from (o.option_key = any (v_new_keys));

        update questions
        set alternate_answers = v_new_alternates,
            marks_to_all = v_new_to_all,
            solution_html = coalesce(p_solution_html, solution_html),
            updated_by = p_user_id
        where id = p_question_id;
    end if;

    perform set_config('app.key_correction', 'off', true);

    select count(*)::integer
    into v_count
    from attempts a
    where a.status = 'submitted'
      and exists (select 1 from test_questions tq where tq.test_id = a.test_id and tq.question_id = p_question_id);

    insert into question_key_corrections (question_id, corrected_by, reason, old_correct_keys, new_correct_keys,
                                          old_numeric_answer, new_numeric_answer, old_numeric_tolerance,
                                          new_numeric_tolerance, attempts_to_rescore, created_at,
                                          old_alternate_answers, new_alternate_answers, old_marks_to_all, new_marks_to_all)
    values (p_question_id, p_user_id, btrim(p_reason), v_old_keys, v_new_keys,
            v_old_numeric, case when v_type = 'numerical' then v_new_numeric end, v_old_tolerance,
            case when v_type = 'numerical' then v_new_tolerance end, v_count, p_now,
            v_old_alternates, v_new_alternates, v_old_to_all, v_new_to_all)
    returning id into v_id;

    return query select 'ok'::text, v_id, v_count;
end;
$$;

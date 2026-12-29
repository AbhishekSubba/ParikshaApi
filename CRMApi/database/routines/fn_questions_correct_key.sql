-- Corrects the answer key of a question that students have already answered, on purpose and on the record.
--
-- The key of such a question is locked (PK010), because changing it changes results. This routine is the one way
-- through: it switches the lock off for its own transaction only, changes the correct options (or the numeric
-- answer and tolerance), and writes a row to question_key_corrections with the old and the new key and the reason.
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
    p_tenant_id uuid,
    p_question_id uuid,
    p_user_id uuid,
    p_correct_keys text[],
    p_numeric_answer double precision,
    p_numeric_tolerance double precision,
    p_reason text,
    p_now timestamptz)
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
    v_id uuid;
    v_count integer;
begin
    select q.type, q.numeric_answer, q.numeric_tolerance
    into v_type, v_old_numeric, v_old_tolerance
    from questions q
    where q.id = p_question_id and q.tenant_id = p_tenant_id and q.deleted_at is null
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

    if v_type = 'numerical' then
        v_new_keys := '{}';
        v_new_tolerance := coalesce(p_numeric_tolerance, v_old_tolerance);
        if p_numeric_answer is null
           or abs(p_numeric_answer) >= 1e300
           or (v_new_tolerance is not null and (v_new_tolerance < 0 or v_new_tolerance >= 1e300)) then
            return query select 'invalid_keys'::text, null::uuid, 0;
            return;
        end if;

        if p_numeric_answer is not distinct from v_old_numeric and v_new_tolerance is not distinct from v_old_tolerance then
            return query select 'no_change'::text, null::uuid, 0;
            return;
        end if;
    else
        select coalesce(array_agg(distinct k order by k), '{}')
        into v_new_keys
        from unnest(coalesce(p_correct_keys, '{}')) as k;

        if cardinality(v_new_keys) = 0
           or cardinality(v_new_keys) <> cardinality(coalesce(p_correct_keys, '{}'))
           or (v_type <> 'multiple' and cardinality(v_new_keys) <> 1)
           or not (v_new_keys <@ v_all_keys) then
            return query select 'invalid_keys'::text, null::uuid, 0;
            return;
        end if;

        if v_new_keys = v_old_keys then
            return query select 'no_change'::text, null::uuid, 0;
            return;
        end if;
    end if;

    perform set_config('app.key_correction', 'on', true);

    if v_type = 'numerical' then
        update questions
        set numeric_answer = p_numeric_answer,
            numeric_tolerance = v_new_tolerance,
            updated_by = p_user_id
        where id = p_question_id;
    else
        update question_options o
        set is_correct = (o.option_key = any (v_new_keys))
        where o.question_id = p_question_id
          and o.is_correct is distinct from (o.option_key = any (v_new_keys));

        update questions set updated_by = p_user_id where id = p_question_id;
    end if;

    perform set_config('app.key_correction', 'off', true);

    select count(*)::integer
    into v_count
    from attempts a
    where a.tenant_id = p_tenant_id
      and a.status = 'submitted'
      and exists (select 1 from test_questions tq where tq.test_id = a.test_id and tq.question_id = p_question_id);

    insert into question_key_corrections (tenant_id, question_id, corrected_by, reason, old_correct_keys, new_correct_keys,
                                          old_numeric_answer, new_numeric_answer, old_numeric_tolerance,
                                          new_numeric_tolerance, attempts_to_rescore, created_at)
    values (p_tenant_id, p_question_id, p_user_id, btrim(p_reason), v_old_keys, v_new_keys,
            v_old_numeric, case when v_type = 'numerical' then p_numeric_answer end, v_old_tolerance,
            case when v_type = 'numerical' then v_new_tolerance end, v_count, p_now)
    returning id into v_id;

    return query select 'ok'::text, v_id, v_count;
end;
$$;

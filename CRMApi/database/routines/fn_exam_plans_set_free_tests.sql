-- Changes how many tests of an exam are free, and logs it. Returns false for an unknown exam.
select app_drop_routine('fn_exam_plans_set_free_tests');

create function fn_exam_plans_set_free_tests(p_user_id uuid, p_exam_code text, p_count integer)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
declare
    v_old integer;
    v_name text;
begin
    -- Not "for update": the application may update this one column only, and the lock below is enough.
    perform pg_advisory_xact_lock(hashtextextended('exam_plans', 24));

    select e.free_test_count, e.short_name into v_old, v_name from exams e where e.code = p_exam_code;
    if not found then
        return false;
    end if;

    if v_old <> p_count then
        update exams e set free_test_count = p_count where e.code = p_exam_code;

        insert into exam_plan_changes (action, subject, old_value, new_value, changed_by)
        values ('free-tests-changed', v_name, to_jsonb(v_old), to_jsonb(p_count), p_user_id);
    end if;

    return true;
end;
$$;

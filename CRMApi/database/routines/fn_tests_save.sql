-- Saves a test and everything inside it in one transaction: the header, the sections, their marking
-- rules, their questions and the batches it is open to. A new test is inserted. An existing test has its
-- sections replaced. p_sections is a json array of
--   { id, name, subject_name, display_order, question_count, duration_minutes, max_attempt_questions,
--     rules: [{ question_type, marks_correct, marks_negative, unattempted_marks, partial_marking, partial_marks_per_option }],
--     question_ids: [uuid, ...] }
-- p_review_status is where the test stands in the checking (see fn_tests_review). Null means draft for a new test and no change for an
-- existing one. The table refuses a scheduled test that is not approved.
-- p_exam_year and p_paper_no say which earlier paper the test was made from. They are saved as given: null means none.
-- Returns false for an unknown test. Raises PK020 when the test has opened, and PK022 for a batch that is
-- not one of this institute's. A batch deleted later may stay on a test that already has it.
select app_drop_routine('fn_tests_save');

create function fn_tests_save(
    p_tenant_id uuid,
    p_user_id uuid,
    p_id uuid,
    p_is_new boolean,
    p_series_id uuid,
    p_exam_code text,
    p_name text,
    p_kind text,
    p_duration_minutes integer,
    p_question_count integer,
    p_total_marks numeric,
    p_status text,
    p_opens_at timestamptz,
    p_closes_at timestamptz,
    p_end_at_window_close boolean,
    p_access_mode text,
    p_languages text[],
    p_timing_mode text,
    p_shuffle_questions boolean,
    p_shuffle_options boolean,
    p_warn_on_tab_switch boolean,
    p_tab_switch_limit integer,
    p_show_answers_after_test boolean,
    p_allow_pause boolean,
    p_max_attempts integer,
    p_results_policy text,
    p_sections jsonb,
    p_batch_ids uuid[],
    p_review_status text default null,
    p_exam_year integer default null,
    p_paper_no integer default null)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
declare
    v_exam_id uuid;
    v_section record;
begin
    select e.id into v_exam_id from exams e where e.code = p_exam_code;
    if v_exam_id is null then
        raise exception 'Unknown exam %', p_exam_code using errcode = 'PK021';
    end if;

    if p_is_new then
        insert into tests (id, tenant_id, series_id, exam_id, name, kind, duration_minutes, question_count, total_marks,
                           status, opens_at, closes_at, end_at_window_close, access_mode, languages, timing_mode,
                           shuffle_questions, shuffle_options, warn_on_tab_switch, tab_switch_limit,
                           show_answers_after_test, allow_pause, max_attempts, results_policy, review_status,
                           published_at, created_by, updated_by, exam_year, paper_no)
        values (p_id, p_tenant_id, p_series_id, v_exam_id, btrim(p_name), p_kind, p_duration_minutes, p_question_count, p_total_marks,
                p_status, p_opens_at, p_closes_at, p_end_at_window_close, p_access_mode, p_languages, p_timing_mode,
                p_shuffle_questions, p_shuffle_options, p_warn_on_tab_switch, p_tab_switch_limit,
                p_show_answers_after_test, p_allow_pause, p_max_attempts, p_results_policy, coalesce(p_review_status, 'draft'),
                case when p_status = 'scheduled' then now() end, p_user_id, p_user_id, p_exam_year::smallint, p_paper_no::smallint);
    else
        perform 1 from tests t where t.id = p_id and t.tenant_id = p_tenant_id and t.deleted_at is null for update;
        if not found then
            return false;
        end if;

        if fn_test_is_open(p_id) then
            raise exception 'This test is open or finished, so it can no longer be changed.' using errcode = 'PK020';
        end if;

        update tests t
        set series_id = p_series_id,
            exam_id = v_exam_id,
            name = btrim(p_name),
            kind = p_kind,
            duration_minutes = p_duration_minutes,
            question_count = p_question_count,
            total_marks = p_total_marks,
            status = p_status,
            opens_at = p_opens_at,
            closes_at = p_closes_at,
            end_at_window_close = p_end_at_window_close,
            access_mode = p_access_mode,
            languages = p_languages,
            timing_mode = p_timing_mode,
            shuffle_questions = p_shuffle_questions,
            shuffle_options = p_shuffle_options,
            warn_on_tab_switch = p_warn_on_tab_switch,
            tab_switch_limit = p_tab_switch_limit,
            show_answers_after_test = p_show_answers_after_test,
            allow_pause = p_allow_pause,
            max_attempts = p_max_attempts,
            results_policy = p_results_policy,
            review_status = coalesce(p_review_status, t.review_status),
            exam_year = p_exam_year::smallint,
            paper_no = p_paper_no::smallint,
            published_at = case when p_status = 'scheduled' then coalesce(t.published_at, now()) else t.published_at end,
            updated_by = p_user_id
        where t.id = p_id;

        delete from test_questions where test_id = p_id;
        delete from test_section_rules where section_id in (select s.id from test_sections s where s.test_id = p_id);
        delete from test_sections where test_id = p_id;
    end if;

    for v_section in
        select x.*
        from jsonb_to_recordset(coalesce(p_sections, '[]'::jsonb)) as x(
            id uuid, name text, subject_name text, display_order integer, question_count integer,
            duration_minutes integer, max_attempt_questions integer, rules jsonb, question_ids jsonb)
    loop
        insert into test_sections (id, tenant_id, test_id, name, subject_name, display_order, question_count,
                                   duration_minutes, max_attempt_questions)
        values (v_section.id, p_tenant_id, p_id, v_section.name, v_section.subject_name, v_section.display_order,
                v_section.question_count, v_section.duration_minutes, v_section.max_attempt_questions);

        insert into test_section_rules (tenant_id, section_id, question_type, marks_correct, marks_negative,
                                        unattempted_marks, partial_marking, partial_marks_per_option)
        select p_tenant_id, v_section.id, r.question_type, r.marks_correct, r.marks_negative,
               coalesce(r.unattempted_marks, 0), coalesce(r.partial_marking, false), r.partial_marks_per_option
        from jsonb_to_recordset(coalesce(v_section.rules, '[]'::jsonb)) as r(
            question_type text, marks_correct numeric, marks_negative numeric, unattempted_marks numeric,
            partial_marking boolean, partial_marks_per_option numeric);

        -- Only questions of this institute are inserted, whatever the caller sent.
        insert into test_questions (tenant_id, test_id, section_id, question_id, display_order)
        select p_tenant_id, p_id, v_section.id, q.id, (e.ord)::integer
        from jsonb_array_elements_text(coalesce(v_section.question_ids, '[]'::jsonb)) with ordinality as e(val, ord)
        join questions q on q.id = e.val::uuid and q.tenant_id = p_tenant_id and q.deleted_at is null;
    end loop;

    -- The foreign key alone would take a batch of any institute.
    if exists (select 1
               from unnest(coalesce(p_batch_ids, array[]::uuid[])) as sent(batch_id)
               where not exists (select 1
                                 from batches b
                                 where b.id = sent.batch_id
                                   and b.tenant_id = p_tenant_id
                                   and (b.deleted_at is null
                                        or exists (select 1 from test_batches tb where tb.test_id = p_id and tb.batch_id = b.id)))) then
        raise exception 'unknown_batch' using errcode = 'PK022';
    end if;

    delete from test_batches where test_id = p_id;
    insert into test_batches (tenant_id, test_id, batch_id)
    select p_tenant_id, p_id, b.batch_id
    from (select distinct unnest(coalesce(p_batch_ids, array[]::uuid[])) as batch_id) b;

    return true;
end;
$$;

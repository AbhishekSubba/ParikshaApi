-- Adds seven free sample papers to try the "five papers without signing in" rule with. They are made from the sample questions and
-- say so in their names: they are not real exam papers. Runs once; returns how many papers it made (0 when they exist already, or
-- when there are fewer than three sample questions). Never called in Production.
select app_drop_routine('fn_seed_demo_previous_year');

create function fn_seed_demo_previous_year(p_tenant_id uuid, p_admin_id uuid, p_now timestamptz)
returns integer
language plpgsql
as $$
#variable_conflict use_column
declare
    v_slug constant text := 'sample-previous-year-papers';
    v_series uuid := gen_random_uuid();
    v_questions uuid[];
    v_subject text;
    v_rules jsonb;
    v_test uuid;
    v_i integer;
begin
    perform pg_advisory_xact_lock(hashtextextended('seed-demo-' || p_tenant_id::text, 0));

    -- A deleted one counts too: the SuperAdmin deleted it on purpose.
    if exists (select 1 from test_series s where s.tenant_id = p_tenant_id and s.slug = v_slug) then
        return 0;
    end if;

    select array_agg(q.id order by q.question_no) into v_questions
    from (select q.id, q.question_no from questions q
          where q.tenant_id = p_tenant_id and q.family = 'jee' and q.status = 'published' and q.deleted_at is null
            and q.type in ('single', 'multiple', 'numerical')
          order by q.question_no limit 8) q;
    if coalesce(array_length(v_questions, 1), 0) < 3 then
        return 0;
    end if;

    select s.name into v_subject from questions q join subjects s on s.id = q.subject_id where q.id = v_questions[1];

    select jsonb_agg(jsonb_build_object(
               'question_type', t.type, 'marks_correct', 4,
               'marks_negative', case t.type when 'single' then 1 when 'multiple' then 2 else 0 end,
               'unattempted_marks', 0, 'partial_marking', false))
    into v_rules
    from (select distinct q.type from questions q where q.id = any (v_questions)) t;

    perform fn_series_create(p_tenant_id, p_admin_id, v_series, 'jee-main', v_slug, 'JEE Main previous-year papers (sample)',
        'Free to try, no sign-in needed for the first five', 'Sample papers for trying the app. They are not real exam papers.',
        array['Free for everyone', 'Solutions after you submit'], 0, 0, 12, 0, 'previous-year');
    perform fn_series_update(p_tenant_id, p_admin_id, v_series, 'JEE Main previous-year papers (sample)', null, 'published', null, null);

    for v_i in 1..7 loop
        v_test := gen_random_uuid();
        perform fn_tests_save(
            p_tenant_id, p_admin_id, v_test, true, v_series, 'jee-main', 'Sample paper ' || v_i, 'full', 30,
            array_length(v_questions, 1), 4 * array_length(v_questions, 1), 'draft', null, null, false,
            'series', array['en'], 'overall', true, true, true, 3, true, false, 3, 'immediate',
            jsonb_build_array(jsonb_build_object(
                'id', gen_random_uuid(), 'name', 'Section A', 'subject_name', v_subject, 'display_order', 1,
                'question_count', array_length(v_questions, 1), 'rules', v_rules, 'question_ids', to_jsonb(v_questions))),
            null, 'approved');
        perform fn_tests_publish(p_tenant_id, p_admin_id, v_test, p_now + make_interval(secs => v_i - 10), null, p_now);
    end loop;

    return 7;
end;
$$;

-- Saves the checked rows of a question sheet as drafts and closes the job, in one transaction: either
-- every row is saved or none is. p_rows is a json array of questions:
--   {id, family, subject_id, topic_id, type, difficulty, stem_html, stem_text, stem_hash, solution_html,
--    marks, negative, numeric_answer, numeric_tolerance, figure_url, figure_alt,
--    options: [{key, html, correct, ord}], alternate_answers, marks_to_all}
-- Raises PK011 when another accepted answer does not fit its question.
-- Returns how many questions were saved.
select app_drop_routine('fn_import_questions_commit');

create function fn_import_questions_commit(p_tenant_id uuid, p_user_id uuid, p_job_id uuid, p_rows jsonb)
returns integer
language plpgsql
as $$
declare
    v_count integer;
begin
    insert into questions (id, tenant_id, family, subject_id, topic_id, type, difficulty,
                           stem_html, stem_text, stem_hash, solution_html,
                           default_marks, default_negative, numeric_answer, numeric_tolerance,
                           figure_url, figure_alt, status, created_by, updated_by, alternate_answers, marks_to_all)
    select r.id, p_tenant_id, r.family, r.subject_id, r.topic_id, r.type, r.difficulty,
           r.stem_html, r.stem_text, r.stem_hash, coalesce(r.solution_html, ''),
           r.marks, coalesce(r.negative, 0), r.numeric_answer, r.numeric_tolerance,
           r.figure_url, r.figure_alt, 'draft', p_user_id, p_user_id,
           coalesce(r.alternate_answers, '[]'::jsonb), coalesce(r.marks_to_all, false)
    from jsonb_to_recordset(coalesce(p_rows, '[]'::jsonb)) as r(
        id uuid, family text, subject_id uuid, topic_id uuid, type text, difficulty text,
        stem_html text, stem_text text, stem_hash text, solution_html text,
        marks numeric, negative numeric, numeric_answer double precision, numeric_tolerance double precision,
        figure_url text, figure_alt text, alternate_answers jsonb, marks_to_all boolean);

    get diagnostics v_count = row_count;

    insert into question_options (tenant_id, question_id, option_key, body_html, is_correct, display_order)
    select p_tenant_id, r.id, o.key, coalesce(o.html, ''), coalesce(o.correct, false), o.ord::smallint
    from jsonb_to_recordset(coalesce(p_rows, '[]'::jsonb)) as r(id uuid, type text, options jsonb)
    cross join lateral jsonb_to_recordset(coalesce(r.options, '[]'::jsonb)) as o(key text, html text, correct boolean, ord integer)
    where r.type <> 'numerical';

    if exists (select 1
               from jsonb_to_recordset(coalesce(p_rows, '[]'::jsonb)) as r(id uuid)
               join questions q on q.id = r.id and q.tenant_id = p_tenant_id
               where not fn_question_alternates_valid(q.type, q.alternate_answers,
                         (select array_agg(o.option_key::text) from question_options o where o.question_id = q.id))) then
        raise exception 'question_incomplete' using errcode = 'PK011';
    end if;

    update import_jobs j
    set status = 'completed', imported_rows = v_count, file_content = null, completed_at = now()
    where j.id = p_job_id
      and j.tenant_id = p_tenant_id
      and j.status = 'processing';

    return v_count;
end;
$$;

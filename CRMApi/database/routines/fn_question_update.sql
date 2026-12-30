-- Saves changes to a question in place. Returns false when the question is not found.
-- p_options is a json array of {key, html, correct, ord}. Options are matched by key, so a question whose
-- answer key is locked can still have its option text corrected. p_new_passage_id is used only when the
-- question becomes a passage question and has no passage yet. A passage is shared by every question that
-- points at it, so changing it here changes it for the others too.
-- p_family is the exam group the question moves to. Leave it null to keep the current one. The subject and
-- topic must belong to that group, which the database checks.
-- p_alternate_answers and p_marks_to_all are part of the key (see 0019). Null keeps what is saved, except that a question that
-- changes its type loses its other accepted answers.
-- Raises PK010 (question_locked) when the answer key of a locked question would change.
-- Raises PK011 (question_incomplete) when a published question has the wrong number of correct options, or when another
-- accepted answer does not fit the question.
select app_drop_routine('fn_question_update');

create function fn_question_update(
    p_tenant_id uuid,
    p_id uuid,
    p_user_id uuid,
    p_subject_id uuid,
    p_topic_id uuid,
    p_type text,
    p_difficulty text,
    p_stem_html text,
    p_stem_text text,
    p_stem_hash text,
    p_solution_html text,
    p_marks numeric,
    p_negative numeric,
    p_numeric_answer double precision,
    p_numeric_tolerance double precision,
    p_figure_url text,
    p_figure_alt text,
    p_figure_caption text,
    p_status text,
    p_options jsonb,
    p_new_passage_id uuid,
    p_passage_title text,
    p_passage_body_html text,
    p_family text default null,
    p_alternate_answers jsonb default null,
    p_marks_to_all boolean default null)
returns boolean
language plpgsql
as $$
declare
    v_passage_id uuid;
    v_correct integer;
begin
    select q.passage_id into v_passage_id
    from questions q
    where q.id = p_id and q.tenant_id = p_tenant_id and q.deleted_at is null
    for update;

    if not found then
        return false;
    end if;

    if p_type = 'passage' then
        if v_passage_id is null then
            v_passage_id := p_new_passage_id;
            insert into passages (id, tenant_id, title, body_html, created_by, updated_by)
            values (v_passage_id, p_tenant_id, coalesce(p_passage_title, ''), coalesce(p_passage_body_html, ''), p_user_id, p_user_id);
        else
            update passages p
            set title = coalesce(p_passage_title, ''), body_html = coalesce(p_passage_body_html, ''), updated_by = p_user_id
            where p.id = v_passage_id;
        end if;
    else
        v_passage_id := null;
    end if;

    update questions q
    set family = coalesce(p_family, q.family),
        subject_id = p_subject_id,
        topic_id = p_topic_id,
        type = p_type,
        difficulty = p_difficulty,
        stem_html = coalesce(p_stem_html, ''),
        stem_text = coalesce(p_stem_text, ''),
        stem_hash = coalesce(p_stem_hash, ''),
        solution_html = coalesce(p_solution_html, ''),
        default_marks = p_marks,
        default_negative = coalesce(p_negative, 0),
        numeric_answer = p_numeric_answer,
        numeric_tolerance = p_numeric_tolerance,
        passage_id = v_passage_id,
        figure_url = p_figure_url,
        figure_alt = p_figure_alt,
        figure_caption = p_figure_caption,
        status = p_status,
        alternate_answers = coalesce(p_alternate_answers, case when q.type = p_type then q.alternate_answers else '[]'::jsonb end),
        marks_to_all = coalesce(p_marks_to_all, q.marks_to_all),
        updated_by = p_user_id
    where q.id = p_id;

    -- Options: change the ones that differ, add the new keys, remove the keys that went away. For a
    -- locked question with the same keys the last two steps touch no row.
    update question_options o
    set body_html = coalesce(x.html, ''), is_correct = coalesce(x.correct, false), display_order = x.ord::smallint
    from jsonb_to_recordset(coalesce(p_options, '[]'::jsonb)) as x(key text, html text, correct boolean, ord integer)
    where o.question_id = p_id
      and o.option_key = x.key
      and p_type <> 'numerical'
      and (o.body_html, o.is_correct, o.display_order)
          is distinct from (coalesce(x.html, ''), coalesce(x.correct, false), x.ord::smallint);

    delete from question_options o
    where o.question_id = p_id
      and (p_type = 'numerical'
           or o.option_key not in (select x.key
                                   from jsonb_to_recordset(coalesce(p_options, '[]'::jsonb)) as x(key text, html text, correct boolean)));

    insert into question_options (tenant_id, question_id, option_key, body_html, is_correct, display_order)
    select p_tenant_id, p_id, x.key, coalesce(x.html, ''), coalesce(x.correct, false), x.ord::smallint
    from jsonb_to_recordset(coalesce(p_options, '[]'::jsonb)) as x(key text, html text, correct boolean, ord integer)
    where p_type <> 'numerical'
      and not exists (select 1 from question_options o where o.question_id = p_id and o.option_key = x.key);

    if not fn_question_alternates_valid(p_type, (select q.alternate_answers from questions q where q.id = p_id),
           (select array_agg(o.option_key::text) from question_options o where o.question_id = p_id)) then
        raise exception 'question_incomplete' using errcode = 'PK011';
    end if;

    if p_status = 'published' then
        select count(*) into v_correct from question_options o where o.question_id = p_id and o.is_correct;
        if (p_type in ('single', 'passage') and v_correct <> 1)
           or (p_type = 'multiple' and v_correct < 1)
           or (p_type = 'numerical' and v_correct <> 0) then
            raise exception 'question_incomplete' using errcode = 'PK011';
        end if;
    end if;

    return true;
end;
$$;

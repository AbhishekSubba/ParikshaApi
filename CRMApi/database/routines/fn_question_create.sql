-- Saves a new question with its options and, for a passage question, its passage. When p_supersedes is
-- given, that question is archived in the same transaction: this is how a locked question is replaced.
-- p_options is a json array of {key, html, correct, ord}.
-- p_alternate_answers holds the answers accepted besides the main one and p_marks_to_all is for a dropped question (see 0019).
-- Raises PK011 (question_incomplete) when a published question has the wrong number of correct options, or when another
-- accepted answer does not fit the question.
-- Returns the new id.
select app_drop_routine('fn_question_create');

create function fn_question_create(
    p_tenant_id uuid,
    p_id uuid,
    p_user_id uuid,
    p_family text,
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
    p_passage_id uuid,
    p_passage_title text,
    p_passage_body_html text,
    p_copied_from_id uuid,
    p_supersedes_id uuid,
    p_alternate_answers jsonb default null,
    p_marks_to_all boolean default false)
returns uuid
language plpgsql
as $$
declare
    v_correct integer;
begin
    if p_type = 'passage' then
        insert into passages (id, tenant_id, title, body_html, created_by, updated_by)
        values (p_passage_id, p_tenant_id, coalesce(p_passage_title, ''), coalesce(p_passage_body_html, ''), p_user_id, p_user_id);
    end if;

    insert into questions (id, tenant_id, family, subject_id, topic_id, type, difficulty,
                           stem_html, stem_text, stem_hash, solution_html,
                           default_marks, default_negative, numeric_answer, numeric_tolerance,
                           passage_id, figure_url, figure_alt, figure_caption,
                           status, copied_from_id, created_by, updated_by, alternate_answers, marks_to_all)
    values (p_id, p_tenant_id, p_family, p_subject_id, p_topic_id, p_type, p_difficulty,
            coalesce(p_stem_html, ''), coalesce(p_stem_text, ''), coalesce(p_stem_hash, ''), coalesce(p_solution_html, ''),
            p_marks, coalesce(p_negative, 0), p_numeric_answer, p_numeric_tolerance,
            case when p_type = 'passage' then p_passage_id end, p_figure_url, p_figure_alt, p_figure_caption,
            p_status, p_copied_from_id, p_user_id, p_user_id,
            coalesce(p_alternate_answers, '[]'::jsonb), coalesce(p_marks_to_all, false));

    insert into question_options (tenant_id, question_id, option_key, body_html, is_correct, display_order)
    select p_tenant_id, p_id, o.key, coalesce(o.html, ''), coalesce(o.correct, false), o.ord::smallint
    from jsonb_to_recordset(coalesce(p_options, '[]'::jsonb)) as o(key text, html text, correct boolean, ord integer)
    where p_type <> 'numerical';

    if not fn_question_alternates_valid(p_type, coalesce(p_alternate_answers, '[]'::jsonb),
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

    if p_supersedes_id is not null then
        update questions q
        set status = 'archived', updated_by = p_user_id
        where q.id = p_supersedes_id
          and q.tenant_id = p_tenant_id
          and q.deleted_at is null;
    end if;

    return p_id;
end;
$$;

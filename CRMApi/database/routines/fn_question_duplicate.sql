-- Copies questions as drafts. p_new_ids holds one new id for each id in p_ids, in the same order.
-- A copy keeps the options and shares the passage of the question it was copied from. Unknown ids are
-- skipped. Returns how many copies were made.
select app_drop_routine('fn_question_duplicate');

create function fn_question_duplicate(p_tenant_id uuid, p_user_id uuid, p_ids uuid[], p_new_ids uuid[])
returns integer
language plpgsql
as $$
declare
    v_count integer;
begin
    if coalesce(cardinality(p_ids), 0) <> coalesce(cardinality(p_new_ids), 0) then
        raise exception 'ids and new ids must have the same length' using errcode = '22023';
    end if;

    insert into questions (id, tenant_id, family, subject_id, topic_id, type, difficulty,
                           stem_html, stem_text, stem_hash, solution_html,
                           default_marks, default_negative, numeric_answer, numeric_tolerance,
                           passage_id, figure_url, figure_alt, figure_caption,
                           status, copied_from_id, created_by, updated_by, alternate_answers, marks_to_all)
    select m.new_id, q.tenant_id, q.family, q.subject_id, q.topic_id, q.type, q.difficulty,
           q.stem_html, q.stem_text, q.stem_hash, q.solution_html,
           q.default_marks, q.default_negative, q.numeric_answer, q.numeric_tolerance,
           q.passage_id, q.figure_url, q.figure_alt, q.figure_caption,
           'draft', q.id, p_user_id, p_user_id, q.alternate_answers, q.marks_to_all
    from unnest(p_ids, p_new_ids) as m(old_id, new_id)
    join questions q on q.id = m.old_id and q.tenant_id = p_tenant_id and q.deleted_at is null;

    get diagnostics v_count = row_count;

    insert into question_options (tenant_id, question_id, option_key, body_html, is_correct, display_order)
    select o.tenant_id, c.id, o.option_key, o.body_html, o.is_correct, o.display_order
    from questions c
    join question_options o on o.question_id = c.copied_from_id
    where c.id = any (p_new_ids)
      and c.tenant_id = p_tenant_id;

    return v_count;
end;
$$;

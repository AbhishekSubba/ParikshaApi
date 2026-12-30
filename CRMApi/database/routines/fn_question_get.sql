-- One question with its options and passage, for the editor. Options come back as a json array of
-- {key, html, correct}. Returns no row for an unknown id or one of another institute.
-- Written in plpgsql so it is not checked until it runs: it calls routines that may be created after it
-- on a first start.
select app_drop_routine('fn_question_get');

create function fn_question_get(p_tenant_id uuid, p_id uuid)
returns table (
    id uuid,
    question_no bigint,
    family text,
    subject_name text,
    topic_name text,
    type text,
    difficulty text,
    stem_html text,
    solution_html text,
    marks_correct numeric,
    marks_lost numeric,
    numeric_answer double precision,
    numeric_tolerance double precision,
    figure_url text,
    figure_alt text,
    figure_caption text,
    passage_title text,
    passage_body_html text,
    status text,
    used_in_tests integer,
    updated_on date,
    created_by_name text,
    options jsonb,
    alternate_answers jsonb,
    marks_to_all boolean)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select q.id,
           q.question_no,
           q.family,
           s.name,
           t.name,
           q.type,
           q.difficulty,
           q.stem_html,
           q.solution_html,
           q.default_marks,
           q.default_negative,
           q.numeric_answer,
           q.numeric_tolerance,
           q.figure_url,
           q.figure_alt,
           q.figure_caption,
           p.title,
           p.body_html,
           q.status,
           fn_question_used_in_tests(q.id),
           (q.updated_at at time zone tn.timezone)::date,
           coalesce(u.full_name, ''),
           (select coalesce(jsonb_agg(jsonb_build_object('key', o.option_key, 'html', o.body_html, 'correct', o.is_correct)
                                      order by o.display_order), '[]'::jsonb)
            from question_options o
            where o.question_id = q.id),
           q.alternate_answers,
           q.marks_to_all
    from questions q
    join subjects s on s.id = q.subject_id
    join topics t on t.id = q.topic_id
    join tenants tn on tn.id = q.tenant_id
    left join passages p on p.id = q.passage_id and p.deleted_at is null
    left join users u on u.id = q.created_by
    where q.id = p_id
      and q.tenant_id = p_tenant_id
      and q.deleted_at is null;
end;
$$;

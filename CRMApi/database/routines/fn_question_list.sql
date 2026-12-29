-- One page of the question bank. Subject and topic are matched by name, because that is how the React
-- app asks. The search matches a question number (Q-10482 or 10482) or the start of any word of the
-- question text. total_count is the number of questions that match, not the number on the page.
-- A page past the end returns no rows, so the API asks again for the first row to learn the total.
select app_drop_routine('fn_question_list');

create function fn_question_list(
    p_tenant_id uuid,
    p_family text,
    p_subject text,
    p_topic text,
    p_type text,
    p_difficulty text,
    p_status text,
    p_search text,
    p_offset integer,
    p_limit integer)
returns table (
    id uuid,
    question_no bigint,
    stem_preview text,
    family text,
    subject_name text,
    topic_name text,
    type text,
    difficulty text,
    marks_correct numeric,
    marks_lost numeric,
    used_in_tests integer,
    updated_on date,
    status text,
    total_count bigint)
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_search text := nullif(btrim(p_search), '');
    v_number bigint;
    v_query tsquery;
    v_words text[];
begin
    if v_search is not null then
        if v_search ~* '^q-?[0-9]{1,18}$' then
            v_number := regexp_replace(v_search, '[^0-9]', '', 'g')::bigint;
        elsif v_search ~ '^[0-9]{1,18}$' then
            v_number := v_search::bigint;
        end if;

        select array_agg(w || ':*')
        into v_words
        from unnest(regexp_split_to_array(lower(v_search), '[^[:alnum:]]+')) as w
        where w <> '';

        if v_words is not null then
            v_query := to_tsquery('simple', array_to_string(v_words, ' & '));
        end if;
    end if;

    return query
    select q.id,
           q.question_no,
           case when length(q.stem_text) > 150 then left(q.stem_text, 147) || '…' else q.stem_text end,
           q.family,
           s.name,
           t.name,
           q.type,
           q.difficulty,
           q.default_marks,
           q.default_negative,
           fn_question_used_in_tests(q.id),
           (q.updated_at at time zone tn.timezone)::date,
           q.status,
           count(*) over ()
    from questions q
    join subjects s on s.id = q.subject_id
    join topics t on t.id = q.topic_id
    join tenants tn on tn.id = q.tenant_id
    where q.tenant_id = p_tenant_id
      and q.deleted_at is null
      and (p_family is null or q.family = p_family)
      and (p_subject is null or lower(s.name) = lower(p_subject))
      and (p_topic is null or lower(t.name) = lower(p_topic))
      and (p_type is null or q.type = p_type)
      and (p_difficulty is null or q.difficulty = p_difficulty)
      and (p_status is null or q.status = p_status)
      and (v_search is null
           or q.question_no = v_number
           or (v_query is not null and q.search_vector @@ v_query))
    order by q.updated_at desc, q.id
    offset greatest(p_offset, 0)
    limit greatest(p_limit, 1);
end;
$$;

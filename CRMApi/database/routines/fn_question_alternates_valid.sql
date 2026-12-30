-- Whether the other accepted answers of a question fit it: {"answer","tolerance"} entries for a numerical question, {"keys"} entries for
-- one with options, using letters it has (p_keys) and exactly one letter unless it is a multiple-answer question.
select app_drop_routine('fn_question_alternates_valid');

create function fn_question_alternates_valid(p_type text, p_alternates jsonb, p_keys text[])
returns boolean
language plpgsql
immutable
as $$
declare
    v_item jsonb;
    v_keys text[];
begin
    if p_alternates is null or jsonb_typeof(p_alternates) <> 'array' or jsonb_array_length(p_alternates) > 5 then
        return false;
    end if;

    for v_item in select e.value from jsonb_array_elements(p_alternates) as e(value) loop
        if p_type = 'numerical' then
            if coalesce(jsonb_typeof(v_item -> 'answer'), '') <> 'number'
               or coalesce(jsonb_typeof(v_item -> 'tolerance'), '') <> 'number' then
                return false;
            end if;

            if abs((v_item ->> 'answer')::numeric) >= 1e300::numeric
               or (v_item ->> 'tolerance')::numeric < 0
               or (v_item ->> 'tolerance')::numeric >= 1e300::numeric then
                return false;
            end if;
        else
            if coalesce(jsonb_typeof(v_item -> 'keys'), '') <> 'array' then
                return false;
            end if;

            select coalesce(array_agg(k.value), '{}') into v_keys from jsonb_array_elements_text(v_item -> 'keys') as k(value);
            if cardinality(v_keys) = 0
               or cardinality(v_keys) <> (select count(distinct k) from unnest(v_keys) as k)
               or (p_type <> 'multiple' and cardinality(v_keys) <> 1)
               or not (v_keys <@ coalesce(p_keys, '{}')) then
                return false;
            end if;
        end if;
    end loop;

    return true;
end;
$$;

-- Puts a person's details into a template. p_values is a json object whose keys are the variable names without the
-- brackets: {"Student name": "Riya Sharma", "Amount": "₹5,000"}. A variable that is not in p_values stays as it is.
-- The template is read once from left to right, so a value that happens to contain "[Amount]" is not filled again.
select app_drop_routine('fn_wa_fill');

create function fn_wa_fill(p_body text, p_values jsonb)
returns text
language plpgsql
immutable
as $$
declare
    v_rest text := coalesce(p_body, '');
    v_out text := '';
    v_match text[];
    v_token text;
    v_at integer;
begin
    loop
        v_match := regexp_match(v_rest, '\[([^\[\]]+)\]');
        exit when v_match is null;

        v_token := '[' || v_match[1] || ']';
        v_at := strpos(v_rest, v_token);
        v_out := v_out || substr(v_rest, 1, v_at - 1)
                 || coalesce(p_values ->> v_match[1], v_token);
        v_rest := substr(v_rest, v_at + length(v_token));
    end loop;

    return v_out || v_rest;
end;
$$;

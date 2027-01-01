-- Changes what one card of the pricing page says and which parts of it are shown. Where its button leads stays as it is.
-- Returns false for an unknown card.
select app_drop_routine('fn_pricing_plans_update');

create function fn_pricing_plans_update(
    p_user_id uuid,
    p_id text,
    p_name text,
    p_tag text,
    p_summary text,
    p_price numeric,
    p_price_note text,
    p_features text[],
    p_hidden_features text[],
    p_highlighted boolean,
    p_cta text,
    p_is_visible boolean,
    p_hidden_parts text[])
returns boolean
language plpgsql
as $$
#variable_conflict use_column
begin
    update pricing_plans p
    set name = p_name,
        tag = p_tag,
        summary = p_summary,
        price = p_price,
        price_note = p_price_note,
        features = p_features,
        hidden_features = p_hidden_features,
        highlighted = p_highlighted,
        cta = p_cta,
        is_visible = p_is_visible,
        hidden_parts = p_hidden_parts,
        updated_by = p_user_id
    where p.id = p_id;

    return found;
end;
$$;

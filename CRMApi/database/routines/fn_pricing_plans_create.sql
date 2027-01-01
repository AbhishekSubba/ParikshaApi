-- Adds a card at the end of the pricing page. Returns false, and adds nothing, when there are already p_max_cards of them (also the ones
-- that are off).
select app_drop_routine('fn_pricing_plans_create');

create function fn_pricing_plans_create(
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
    p_action text,
    p_is_visible boolean,
    p_hidden_parts text[],
    p_max_cards integer)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
begin
    -- One at a time, so two new cards cannot take the same place or pass the limit together.
    perform pg_advisory_xact_lock(hashtextextended('pricing_plans', 22));

    if (select count(*) from pricing_plans) >= p_max_cards then
        return false;
    end if;

    insert into pricing_plans (id, position, name, tag, summary, price, price_note, features, hidden_features,
                               highlighted, cta, action, is_visible, hidden_parts, updated_by)
    select p_id, coalesce(max(p.position), 0) + 1, p_name, p_tag, p_summary, p_price, p_price_note, p_features, p_hidden_features,
           p_highlighted, p_cta, p_action, p_is_visible, p_hidden_parts, p_user_id
    from pricing_plans p;

    return true;
end;
$$;

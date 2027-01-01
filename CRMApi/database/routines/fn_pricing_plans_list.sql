-- The cards of the pricing page in their order, with what is hidden on each. p_visible_only leaves out the cards an Admin switched off.
-- The service takes the hidden parts out before a visitor sees a card.
select app_drop_routine('fn_pricing_plans_list');

create function fn_pricing_plans_list(p_visible_only boolean)
returns table (
    id text,
    name text,
    tag text,
    summary text,
    price numeric,
    price_note text,
    features text[],
    hidden_features text[],
    highlighted boolean,
    cta text,
    action text,
    is_visible boolean,
    hidden_parts text[])
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select p.id, p.name, p.tag, p.summary, p.price, p.price_note, p.features, p.hidden_features,
           p.highlighted, p.cta, p.action, p.is_visible, p.hidden_parts
    from pricing_plans p
    where p.is_visible or not p_visible_only
    order by p.position;
end;
$$;

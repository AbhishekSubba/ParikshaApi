-- Spreads an amount over the open instalments of a plan, oldest first, and writes which instalment got how much.
-- The plan's instalments are locked. Returns the part that was placed. An amount above the balance places only the balance.
select app_drop_routine('fn_fees_allocate');

create function fn_fees_allocate(p_tenant_id uuid, p_plan_id uuid, p_payment_id uuid, p_amount numeric, p_paid_on date)
returns numeric
language plpgsql
as $$
#variable_conflict use_column
declare
    v_left numeric := p_amount;
    v_room numeric;
    v_use numeric;
    v_row record;
begin
    for v_row in
        select i.id, i.amount, i.paid_amount
        from fee_instalments i
        where i.plan_id = p_plan_id and i.tenant_id = p_tenant_id and i.paid_amount < i.amount
        order by i.no
        for update
    loop
        exit when v_left <= 0;
        v_room := v_row.amount - v_row.paid_amount;
        v_use := least(v_room, v_left);

        update fee_instalments i
        set paid_amount = i.paid_amount + v_use,
            paid_on = case when i.paid_amount + v_use >= i.amount then p_paid_on else i.paid_on end
        where i.id = v_row.id;
        insert into payment_allocations (payment_id, instalment_id, tenant_id, amount)
        values (p_payment_id, v_row.id, p_tenant_id, v_use);

        v_left := v_left - v_use;
    end loop;

    return p_amount - v_left;
end;
$$;

-- Adds a student who can sign in with Google, optionally into a batch, and gives the series chosen. Returns:
--   ok | duplicate_email (the Gmail is already an account) | batch_not_found | batch_full | series_not_found
-- Nothing is saved unless the answer is ok.
select app_drop_routine('fn_students_add');

create function fn_students_add(
    p_tenant_id uuid,
    p_actor_id uuid,
    p_id uuid,
    p_email text,
    p_email_key text,
    p_full_name text,
    p_phone text,
    p_city text,
    p_batch_id uuid,
    p_series_ids uuid[])
returns text
language plpgsql
as $$
#variable_conflict use_column
declare
    v_series uuid[];
    v_seats integer;
    v_item record;
begin
    v_series := array(select distinct s from unnest(coalesce(p_series_ids, array[]::uuid[])) as s);

    if (select count(*)
        from test_series s
        where s.tenant_id = p_tenant_id and s.deleted_at is null and s.id = any (v_series))
       <> coalesce(array_length(v_series, 1), 0) then
        return 'series_not_found';
    end if;

    -- The batch row is locked until the end, so the seat that was free stays free.
    if p_batch_id is not null then
        select b.seats into v_seats
        from batches b
        where b.id = p_batch_id and b.tenant_id = p_tenant_id and b.deleted_at is null
        for update;

        if not found then
            return 'batch_not_found';
        end if;

        if (select count(*) from batch_students m where m.batch_id = p_batch_id and m.left_on is null) >= v_seats then
            return 'batch_full';
        end if;
    end if;

    begin
        perform fn_students_create(p_tenant_id, p_id, p_email, p_email_key, p_full_name, p_phone, p_city);
    exception
        when unique_violation then
            return 'duplicate_email';
    end;

    if p_batch_id is not null then
        perform fn_batches_add_students(p_tenant_id, p_actor_id, p_batch_id, array[p_id]);
    end if;

    for v_item in
        select s.id, s.validity_months
        from test_series s
        where s.id = any (v_series) and s.tenant_id = p_tenant_id
    loop
        perform fn_subscriptions_grant(p_tenant_id, p_actor_id, p_id, v_item.id, 'manual', null, null, 0,
                                       now(), now() + make_interval(months => v_item.validity_months));
    end loop;

    return 'ok';
end;
$$;

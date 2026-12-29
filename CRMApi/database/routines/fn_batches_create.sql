-- Opens a batch and links the test series that students of the batch get. Returns:
--   ok | duplicate_name (another live batch of this institute has the name) | series_not_found
select app_drop_routine('fn_batches_create');

create function fn_batches_create(
    p_tenant_id uuid,
    p_id uuid,
    p_actor_id uuid,
    p_name text,
    p_family text,
    p_schedule text,
    p_teacher_name text,
    p_seats integer,
    p_fee_per_student numeric,
    p_starts_on date,
    p_series_ids uuid[])
returns text
language plpgsql
as $$
#variable_conflict use_column
declare
    v_series uuid[];
begin
    v_series := array(select distinct s from unnest(coalesce(p_series_ids, array[]::uuid[])) as s);

    if (select count(*)
        from test_series s
        where s.tenant_id = p_tenant_id and s.deleted_at is null and s.id = any (v_series))
       <> coalesce(array_length(v_series, 1), 0) then
        return 'series_not_found';
    end if;

    insert into batches (id, tenant_id, name, family, schedule, teacher_name, seats, fee_per_student, starts_on, created_by)
    values (p_id, p_tenant_id, p_name, p_family, coalesce(p_schedule, ''), coalesce(p_teacher_name, ''),
            p_seats, p_fee_per_student, p_starts_on, p_actor_id);

    insert into batch_series (tenant_id, batch_id, series_id)
    select p_tenant_id, p_id, s from unnest(v_series) as s;

    return 'ok';
exception
    when unique_violation then
        return 'duplicate_name';
end;
$$;

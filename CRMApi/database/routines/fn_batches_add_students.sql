-- Puts students into a batch. All or nothing: when the new students do not fit, nobody is added.
-- A student who is in another batch moves (the old row gets a left_on day). A student who joins also gets the
-- test series linked to the batch, for the validity of each series, with the source "batch".
-- One row for each student id given, with an outcome:
--   added | already (already in this batch) | not_found (not a student of this institute)
-- or a single row with a null student_id and the outcome batch_not_found or batch_full (no changes made).
select app_drop_routine('fn_batches_add_students');

create function fn_batches_add_students(p_tenant_id uuid, p_actor_id uuid, p_batch_id uuid, p_student_ids uuid[])
returns table (outcome text, student_id uuid)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_seats integer;
    v_filled integer;
    v_new integer;
    v_today date := (now() at time zone 'Asia/Kolkata')::date;
    v_ids uuid[];
    v_id uuid;
    v_series record;
begin
    select b.seats into v_seats
    from batches b
    where b.id = p_batch_id and b.tenant_id = p_tenant_id and b.deleted_at is null
    for update;

    if not found then
        return query select 'batch_not_found'::text, null::uuid;
        return;
    end if;

    v_ids := array(select distinct s from unnest(coalesce(p_student_ids, array[]::uuid[])) as s);

    select count(*)::integer into v_filled
    from batch_students m where m.batch_id = p_batch_id and m.left_on is null;

    select count(*)::integer into v_new
    from users u
    where u.id = any (v_ids)
      and u.tenant_id = p_tenant_id and u.role = 'Student' and u.deleted_at is null
      and not exists (select 1 from batch_students m where m.batch_id = p_batch_id and m.student_id = u.id and m.left_on is null);

    if v_filled + v_new > v_seats then
        return query select 'batch_full'::text, null::uuid;
        return;
    end if;

    foreach v_id in array v_ids loop
        if not exists (select 1 from users u
                       where u.id = v_id and u.tenant_id = p_tenant_id and u.role = 'Student' and u.deleted_at is null) then
            return query select 'not_found'::text, v_id;
        elsif exists (select 1 from batch_students m where m.batch_id = p_batch_id and m.student_id = v_id and m.left_on is null) then
            return query select 'already'::text, v_id;
        else
            update batch_students m
            set left_on = greatest(v_today, m.joined_on)
            where m.student_id = v_id and m.left_on is null;

            insert into batch_students (tenant_id, batch_id, student_id, joined_on, added_by)
            values (p_tenant_id, p_batch_id, v_id, v_today, p_actor_id);

            for v_series in
                select s.id, s.validity_months
                from batch_series bs
                join test_series s on s.id = bs.series_id and s.deleted_at is null
                where bs.batch_id = p_batch_id
            loop
                perform fn_subscriptions_grant(p_tenant_id, p_actor_id, v_id, v_series.id, 'batch', null, null, 0,
                                               now(), now() + make_interval(months => v_series.validity_months));
            end loop;

            return query select 'added'::text, v_id;
        end if;
    end loop;
end;
$$;

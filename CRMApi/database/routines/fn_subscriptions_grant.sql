-- Gives a student a series. A student who already holds it has the end date moved out, never in, and
-- the amount added up. Returns no row when the student is not a student of this institute.
select app_drop_routine('fn_subscriptions_grant');

create function fn_subscriptions_grant(
    p_tenant_id uuid,
    p_actor_id uuid,
    p_student_id uuid,
    p_series_id uuid,
    p_source text,
    p_payment_id uuid,
    p_coupon_id uuid,
    p_amount_paid numeric,
    p_valid_from timestamptz,
    p_valid_until timestamptz)
returns table (id uuid, valid_until timestamptz, extended boolean)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_existing uuid;
begin
    if not exists (select 1 from users u
                   where u.id = p_student_id and u.tenant_id = p_tenant_id and u.role = 'Student' and u.deleted_at is null)
       or not exists (select 1 from test_series s
                      where s.id = p_series_id and s.tenant_id = p_tenant_id and s.deleted_at is null) then
        return;
    end if;

    select u.id into v_existing
    from series_subscriptions u
    where u.student_id = p_student_id and u.series_id = p_series_id and u.status = 'active'
    for update;

    if v_existing is not null then
        return query
        update series_subscriptions u
        set valid_until = greatest(u.valid_until, p_valid_until),
            amount_paid = u.amount_paid + coalesce(p_amount_paid, 0),
            payment_id = coalesce(p_payment_id, u.payment_id),
            coupon_id = coalesce(p_coupon_id, u.coupon_id)
        where u.id = v_existing
        returning u.id, u.valid_until, true;
    else
        return query
        insert into series_subscriptions (tenant_id, student_id, series_id, source, payment_id, coupon_id,
                                          amount_paid, valid_from, valid_until, status, created_by)
        values (p_tenant_id, p_student_id, p_series_id, p_source, p_payment_id, p_coupon_id,
                coalesce(p_amount_paid, 0), p_valid_from, p_valid_until, 'active', p_actor_id)
        returning series_subscriptions.id, series_subscriptions.valid_until, false;
    end if;
end;
$$;

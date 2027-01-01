-- Gives a student a plan, with what they paid for it, and logs it: by hand, or for the online payment p_payment_id. It runs for the plan's months from now, or, when the student
-- already has this plan, from the day that one ends. Each time is its own row. Returns no row for an unknown plan or a person who is not
-- a student.
select app_drop_routine('fn_student_plans_give');

create function fn_student_plans_give(
    p_actor_id uuid,
    p_student_id uuid,
    p_plan_id uuid,
    p_price_paid numeric,
    p_now timestamptz,
    p_payment_id uuid default null)
returns table (id uuid, valid_from timestamptz, valid_until timestamptz, extended boolean)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_plan record;
    v_end timestamptz;
    v_from timestamptz;
    v_until timestamptz;
    v_id uuid;
begin
    -- Also keeps what the plan holds still while it is given.
    perform pg_advisory_xact_lock(hashtextextended('exam_plans', 24));

    select p.name, p.validity_months into v_plan from exam_plans p where p.id = p_plan_id;
    -- Money that arrived is always honoured, so the person is checked only when the plan is given by hand.
    if not found
       or (p_payment_id is null
           and not exists (select 1 from users u where u.id = p_student_id and u.role = 'Student' and u.deleted_at is null)) then
        return;
    end if;

    select max(sp.valid_until) into v_end
    from student_plans sp
    where sp.student_id = p_student_id and sp.plan_id = p_plan_id and sp.status = 'active' and sp.valid_until > p_now;

    v_from := coalesce(v_end, p_now);
    v_until := v_from + make_interval(months => v_plan.validity_months);

    insert into student_plans (student_id, plan_id, source, payment_id, price_paid, valid_from, valid_until, given_by)
    values (p_student_id, p_plan_id, case when p_payment_id is null then 'manual' else 'purchase' end, p_payment_id, p_price_paid, v_from, v_until, p_actor_id)
    returning student_plans.id into v_id;

    insert into exam_plan_changes (action, plan_id, student_id, subject, new_value, changed_by)
    values ('plan-given', p_plan_id, p_student_id, v_plan.name,
            jsonb_build_object('pricePaid', p_price_paid, 'validFrom', v_from, 'validUntil', v_until), p_actor_id);

    return query select v_id, v_from, v_until, v_end is not null;
end;
$$;

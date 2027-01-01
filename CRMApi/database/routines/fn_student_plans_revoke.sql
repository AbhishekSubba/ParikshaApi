-- Takes back one plan a student got, and logs it. Returns false when there is no such active record.
select app_drop_routine('fn_student_plans_revoke');

create function fn_student_plans_revoke(p_actor_id uuid, p_id uuid)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
declare
    v_row record;
begin
    update student_plans sp
    set status = 'revoked', revoked_by = p_actor_id, revoked_at = now()
    where sp.id = p_id and sp.status = 'active'
    returning sp.plan_id, sp.student_id, sp.price_paid, sp.valid_from, sp.valid_until into v_row;

    if not found then
        return false;
    end if;

    insert into exam_plan_changes (action, plan_id, student_id, subject, old_value, changed_by)
    select 'plan-taken-away', p.id, v_row.student_id, p.name,
           jsonb_build_object('pricePaid', v_row.price_paid, 'validFrom', v_row.valid_from, 'validUntil', v_row.valid_until), p_actor_id
    from exam_plans p where p.id = v_row.plan_id;

    return true;
end;
$$;

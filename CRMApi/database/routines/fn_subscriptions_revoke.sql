-- Takes a series away from a student. Returns false when the student has no active subscription to it.
select app_drop_routine('fn_subscriptions_revoke');

create function fn_subscriptions_revoke(p_tenant_id uuid, p_student_id uuid, p_series_id uuid)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
begin
    update series_subscriptions u
    set status = 'revoked'
    where u.tenant_id = p_tenant_id
      and u.student_id = p_student_id
      and u.series_id = p_series_id
      and u.status = 'active';

    return found;
end;
$$;

-- Approves or rejects a waiting application. Approved: the person becomes a Teacher with the subjects given (they may be chosen later too).
-- Rejected: the person is a Student again and can apply once more.
-- Returns ok | not_found | already_decided
select app_drop_routine('fn_teacher_applications_decide');

create function fn_teacher_applications_decide(
    p_tenant_id uuid,
    p_actor_id uuid,
    p_id uuid,
    p_approve boolean,
    p_note text,
    p_subject_ids uuid[],
    p_now timestamptz)
returns text
language plpgsql
as $$
declare
    a record;
begin
    select * into a from teacher_applications where id = p_id and tenant_id = p_tenant_id and deleted_at is null for update;
    if not found or not exists (select 1 from users u where u.id = a.user_id and u.deleted_at is null) then
        return 'not_found';
    end if;
    if a.status <> 'pending' then
        return 'already_decided';
    end if;

    update teacher_applications
    set status = case when p_approve then 'approved' else 'rejected' end,
        decision_note = nullif(btrim(p_note), ''),
        decided_by = p_actor_id,
        decided_at = p_now
    where id = p_id;

    -- Only an Applicant changes role here, so a decision can never touch an account that became something else meanwhile.
    update users
    set role = case when p_approve then 'Teacher' else 'Student' end
    where id = a.user_id and role = 'Applicant';

    if p_approve then
        -- A teacher does not keep a student's seat in a batch.
        update batch_students
        set left_on = greatest(joined_on, (p_now at time zone 'Asia/Kolkata')::date)
        where student_id = a.user_id and tenant_id = p_tenant_id and left_on is null;

        insert into staff_profiles (user_id, tenant_id, area)
        values (a.user_id, p_tenant_id, left(a.subjects_text, 60))
        on conflict (user_id) do update set area = excluded.area, deleted_at = null;

        perform 1 from fn_teacher_subjects_replace(p_tenant_id, a.user_id, coalesce(p_subject_ids, array[]::uuid[]));
    end if;

    return 'ok';
end;
$$;

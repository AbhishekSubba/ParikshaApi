-- The students a campaign group holds, one row each, with the phone as ten digits. A student with no usable phone number is not
-- in any group. opted_in is what the student chose on the profile screen (WhatsApp reminders, on unless switched off).
--   overdue-fees   students on a fee plan with an instalment past its due day
--   all-students   every student who is not disabled
--   batch:<id>     the students now in one batch
-- An unknown key holds nobody. p_today is today in India.
select app_drop_routine('fn_wa_audience_members');

create function fn_wa_audience_members(p_tenant_id uuid, p_key text, p_today date)
returns table (
    student_id uuid,
    student_name text,
    phone text,
    opted_in boolean,
    batch_id uuid,
    batch_name text)
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_batch uuid;
begin
    if p_key ~ '^batch:[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$' then
        v_batch := substr(p_key, 7)::uuid;
    elsif coalesce(p_key, '') not in ('overdue-fees', 'all-students') then
        return;
    end if;

    return query
    select u.id,
           u.full_name,
           fn_wa_phone(u.phone),
           coalesce(sp.whatsapp_reminders, true),
           b.id,
           b.name
    from users u
    left join student_profiles sp on sp.user_id = u.id
    left join batch_students bs on bs.student_id = u.id and bs.left_on is null
    left join batches b on b.id = bs.batch_id and b.deleted_at is null
    where u.tenant_id = p_tenant_id
      and u.role = 'Student'
      and u.status <> 'disabled'
      and u.deleted_at is null
      and fn_wa_phone(u.phone) is not null
      and (case
               when v_batch is not null then bs.batch_id = v_batch
               when p_key = 'overdue-fees' then exists (
                   select 1
                   from fee_plans fp
                   join fee_instalments i on i.plan_id = fp.id
                   where fp.student_id = u.id
                     and fp.tenant_id = p_tenant_id
                     and fp.status = 'active'
                     and fp.deleted_at is null
                     and i.paid_amount < i.amount
                     and i.due_on < p_today)
               else true
           end)
    order by lower(u.full_name), u.id;
end;
$$;

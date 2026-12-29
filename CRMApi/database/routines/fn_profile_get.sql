-- A student's own profile with the choices they made on the profile screen. Returns no row for an unknown student.
select app_drop_routine('fn_profile_get');

create function fn_profile_get(p_tenant_id uuid, p_student_id uuid)
returns table (
    id uuid,
    full_name text,
    email text,
    phone text,
    city text,
    batch_name text,
    question_language text,
    whatsapp_reminders boolean,
    show_name_on_leaderboard boolean,
    weekly_email boolean)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select u.id,
           u.full_name,
           u.email,
           coalesce(u.phone, ''),
           coalesce(sp.city, ''),
           fn_student_batch_name(p_tenant_id, u.id),
           u.preferred_language,
           coalesce(sp.whatsapp_reminders, true),
           coalesce(sp.show_name_on_leaderboard, true),
           coalesce(sp.weekly_email, false)
    from users u
    left join student_profiles sp on sp.user_id = u.id
    where u.id = p_student_id
      and u.tenant_id = p_tenant_id
      and u.role = 'Student'
      and u.deleted_at is null;
end;
$$;

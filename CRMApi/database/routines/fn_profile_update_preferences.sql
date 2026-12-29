-- Changes the choices a student made. A null argument leaves that choice as it is. Returns how many students were changed (0 or 1).
select app_drop_routine('fn_profile_update_preferences');

create function fn_profile_update_preferences(
    p_tenant_id uuid,
    p_student_id uuid,
    p_question_language text,
    p_whatsapp_reminders boolean,
    p_show_name_on_leaderboard boolean,
    p_weekly_email boolean)
returns integer
language plpgsql
as $$
#variable_conflict use_column
begin
    if not exists (select 1 from users u
                   where u.id = p_student_id and u.tenant_id = p_tenant_id and u.role = 'Student' and u.deleted_at is null) then
        return 0;
    end if;

    insert into student_profiles (user_id, tenant_id)
    values (p_student_id, p_tenant_id)
    on conflict (user_id) do nothing;

    update student_profiles sp
    set whatsapp_reminders = coalesce(p_whatsapp_reminders, sp.whatsapp_reminders),
        show_name_on_leaderboard = coalesce(p_show_name_on_leaderboard, sp.show_name_on_leaderboard),
        weekly_email = coalesce(p_weekly_email, sp.weekly_email)
    where sp.user_id = p_student_id;

    if p_question_language is not null then
        update users set preferred_language = p_question_language where id = p_student_id;
    end if;

    return 1;
end;
$$;

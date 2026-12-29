-- The students a leaderboard scope compares. all-india is every student, so it is never asked for here.
--   my-city   students whose profile has the same city (compared without case and spaces); none when this student has no city
--   my-batch  students who share a batch with this student (Module 6; none until then)
select app_drop_routine('fn_results_scope_students');

create function fn_results_scope_students(p_tenant_id uuid, p_student_id uuid, p_scope text)
returns table (student_id uuid)
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_city text;
begin
    if p_scope = 'my-city' then
        select nullif(lower(btrim(sp.city)), '')
        into v_city
        from student_profiles sp
        where sp.user_id = p_student_id and sp.tenant_id = p_tenant_id;

        if v_city is null then
            return;
        end if;

        return query
        select sp.user_id
        from student_profiles sp
        where sp.tenant_id = p_tenant_id
          and sp.city is not null
          and lower(btrim(sp.city)) = v_city;
    elsif p_scope = 'my-batch' then
        return query
        select m.student_id from fn_batch_mates(p_tenant_id, p_student_id) m;
    end if;
end;
$$;

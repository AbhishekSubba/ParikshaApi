-- The rows of a leaderboard: the first p_top places, and the p_around places each side of the student. The rows of
-- the two groups can overlap, and each place comes back once. rank is the place in the scope, from 1.
-- The service decides how a name is shown (full or initials) from full_name and show_name.
-- Returns nothing when the student has no scored first attempt on the test or the scope has no students.
select app_drop_routine('fn_results_board_rows');

create function fn_results_board_rows(
    p_tenant_id uuid,
    p_test_id uuid,
    p_student_id uuid,
    p_scope text,
    p_top integer,
    p_around integer)
returns table (
    rank integer,
    student_id uuid,
    full_name text,
    city text,
    score numeric,
    show_name boolean,
    is_you boolean)
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_attempt_id uuid;
    v_rank integer;
    v_code text;
    v_offset integer;
begin
    select r.attempt_id into v_attempt_id
    from attempt_results r
    where r.tenant_id = p_tenant_id and r.test_id = p_test_id and r.student_id = p_student_id and r.is_ranked;

    if v_attempt_id is null then
        return;
    end if;

    select pos.code, pos.rank into v_code, v_rank from fn_results_position(p_tenant_id, v_attempt_id, p_scope) pos;
    if v_code <> 'ok' then
        return;
    end if;

    v_offset := greatest(v_rank - 1 - greatest(p_around, 0), 0);

    return query
    with scoped as (
        select r.attempt_id, r.student_id, r.score, r.time_taken_seconds, r.submitted_at
        from attempt_results r
        where r.tenant_id = p_tenant_id
          and r.test_id = p_test_id
          and r.is_ranked
          and (p_scope = 'all-india'
               or r.student_id in (select s.student_id from fn_results_scope_students(p_tenant_id, p_student_id, p_scope) s))
    ),
    top_rows as (
        select x.*, (row_number() over (order by x.score desc, x.time_taken_seconds, x.submitted_at, x.attempt_id))::integer as place
        from (select * from scoped
              order by score desc, time_taken_seconds, submitted_at, attempt_id
              limit greatest(p_top, 0)) x
    ),
    near_rows as (
        select x.*, (v_offset + row_number() over (order by x.score desc, x.time_taken_seconds, x.submitted_at, x.attempt_id))::integer as place
        from (select * from scoped
              order by score desc, time_taken_seconds, submitted_at, attempt_id
              offset v_offset
              limit greatest(p_around, 0) * 2 + 1) x
    ),
    wanted as (
        select * from top_rows
        union
        select * from near_rows
    )
    select w.place,
           w.student_id,
           u.full_name,
           coalesce(btrim(sp.city), ''),
           w.score,
           coalesce(sp.show_name_on_leaderboard, true),
           w.student_id = p_student_id
    from wanted w
    join users u on u.id = w.student_id
    left join student_profiles sp on sp.user_id = w.student_id
    order by w.place;
end;
$$;

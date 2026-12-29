-- Where one scored attempt stands among the first attempts of a test, inside a scope.
--
-- rank      1 + the number of students ahead. Ahead means a higher score, then a shorter time, then an earlier
--           submit, then the smaller attempt id, so two students never share a rank.
-- total     the first attempts in the scope, this one included even when it is a later attempt of its student.
-- percentile  the NTA way: 100 x (students with a score equal to or lower than this one) / total, this one counted.
--
-- code is ok, no_result (the attempt has no score), no_city or no_batch (the scope has no students to compare).
select app_drop_routine('fn_results_position');

create function fn_results_position(p_tenant_id uuid, p_attempt_id uuid, p_scope text)
returns table (code text, rank integer, total integer, percentile numeric)
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_a attempt_results%rowtype;
    v_ahead integer;
    v_others integer;
    v_not_ahead integer;
begin
    select * into v_a
    from attempt_results r
    where r.attempt_id = p_attempt_id and r.tenant_id = p_tenant_id;

    if not found then
        return query select 'no_result'::text, 0, 0, 0::numeric;
        return;
    end if;

    if p_scope <> 'all-india' and not exists (select 1 from fn_results_scope_students(p_tenant_id, v_a.student_id, p_scope)) then
        return query select (case when p_scope = 'my-city' then 'no_city' else 'no_batch' end)::text, 0, 0, 0::numeric;
        return;
    end if;

    select count(*) filter (where r.score > v_a.score
                                  or (r.score = v_a.score
                                      and (r.time_taken_seconds, r.submitted_at, r.attempt_id)
                                          < (v_a.time_taken_seconds, v_a.submitted_at, v_a.attempt_id))),
           count(*),
           count(*) filter (where r.score <= v_a.score)
    into v_ahead, v_others, v_not_ahead
    from attempt_results r
    where r.tenant_id = p_tenant_id
      and r.test_id = v_a.test_id
      and r.is_ranked
      and r.attempt_id <> p_attempt_id
      and (p_scope = 'all-india'
           or r.student_id in (select s.student_id from fn_results_scope_students(p_tenant_id, v_a.student_id, p_scope) s));

    return query select 'ok'::text,
                        v_ahead + 1,
                        v_others + 1,
                        round(100.0 * (v_not_ahead + 1) / (v_others + 1), 4);
end;
$$;

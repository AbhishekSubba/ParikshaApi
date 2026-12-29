-- The head of a leaderboard: where a student stands in a scope, using their first attempt of the test.
-- code is ok, not_found (no such test), no_result (the student has no scored first attempt), no_city or no_batch.
select app_drop_routine('fn_results_board_summary');

create function fn_results_board_summary(p_tenant_id uuid, p_test_id uuid, p_student_id uuid, p_scope text)
returns table (
    code text,
    test_name text,
    series_label text,
    results_visible boolean,
    rank integer,
    total integer,
    score numeric,
    max_score numeric,
    percentile numeric)
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_name text;
    v_label text;
    v_visible boolean;
    v_result attempt_results%rowtype;
    v_pos record;
begin
    select t.name,
           coalesce(s.name, e.name),
           fn_results_visible(t.results_policy, t.results_published_at,
                              fn_test_effective_status(t.status, t.opens_at, t.closes_at))
    into v_name, v_label, v_visible
    from tests t
    join exams e on e.id = t.exam_id
    left join test_series s on s.id = t.series_id
    where t.id = p_test_id and t.tenant_id = p_tenant_id and t.deleted_at is null;

    if not found then
        return query select 'not_found'::text, ''::text, ''::text, false, 0, 0, 0::numeric, 0::numeric, 0::numeric;
        return;
    end if;

    select * into v_result
    from attempt_results r
    where r.tenant_id = p_tenant_id and r.test_id = p_test_id and r.student_id = p_student_id and r.is_ranked;

    if not found then
        return query select 'no_result'::text, v_name, v_label, v_visible, 0, 0, 0::numeric, 0::numeric, 0::numeric;
        return;
    end if;

    select * into v_pos from fn_results_position(p_tenant_id, v_result.attempt_id, p_scope);

    return query select v_pos.code, v_name, v_label, v_visible, v_pos.rank, v_pos.total,
                        v_result.score, v_result.max_score, v_pos.percentile;
end;
$$;

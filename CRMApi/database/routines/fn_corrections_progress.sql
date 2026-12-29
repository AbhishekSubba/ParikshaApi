-- Records how far the rescoring after a key correction has got. p_finished stamps the end.
select app_drop_routine('fn_corrections_progress');

create function fn_corrections_progress(
    p_tenant_id uuid,
    p_correction_id uuid,
    p_rescored integer,
    p_finished boolean,
    p_now timestamptz)
returns void
language plpgsql
as $$
begin
    update question_key_corrections c
    set rescored_attempts = greatest(c.rescored_attempts, p_rescored),
        finished_at = case when p_finished then coalesce(c.finished_at, p_now) else c.finished_at end
    where c.id = p_correction_id and c.tenant_id = p_tenant_id;
end;
$$;

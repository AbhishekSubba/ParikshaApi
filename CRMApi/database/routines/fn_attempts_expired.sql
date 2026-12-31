-- Attempts that are still running after their clock and the grace after it. The sweep submits them.
-- Run in platform scope, since it looks across institutes. At most p_limit, the oldest first.
select app_drop_routine('fn_attempts_expired');

create function fn_attempts_expired(p_now timestamptz, p_limit integer)
returns table (attempt_id uuid, platform_id uuid)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select a.id, (select g.id from platform_profile g)
    from attempts a
    join tests t on t.id = a.test_id
    where a.status = 'in_progress'
      and a.deadline_at + make_interval(secs => t.submit_grace_seconds) < p_now
    order by a.deadline_at
    limit greatest(p_limit, 1);
end;
$$;

-- Submitted attempts of the last three days that have no score yet. The scoring runs right after a submit, so
-- anything still unscored after 30 seconds was missed (the server stopped, the scoring failed). The sweep scores
-- these. Older ones are scored when a student opens the result. Looks across institutes.
select app_drop_routine('fn_results_unscored');

create function fn_results_unscored(p_now timestamptz, p_limit integer)
returns table (platform_id uuid, attempt_id uuid)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select (select g.id from platform_profile g), a.id
    from attempts a
    where a.status = 'submitted'
      and a.submitted_at >= p_now - interval '3 days'
      and a.submitted_at < p_now - interval '30 seconds'
      and not exists (select 1 from attempt_results r where r.attempt_id = a.id)
    order by a.submitted_at
    limit greatest(coalesce(p_limit, 100), 1);
end;
$$;

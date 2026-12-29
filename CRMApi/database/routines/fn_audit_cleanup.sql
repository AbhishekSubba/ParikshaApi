-- Deletes the oldest audit rows that are older than p_before, at most p_limit at a time, for every institute.
-- Only the platform scope may delete (the table's delete policy). Returns how many rows went; the job calls again while it is the limit.
select app_drop_routine('fn_audit_cleanup');

create function fn_audit_cleanup(p_before timestamptz, p_limit integer)
returns integer
language plpgsql
as $$
declare
    v_count integer;
begin
    with doomed as (
        select a.id
        from audit_logs a
        where a.created_at < p_before
        order by a.created_at
        limit greatest(p_limit, 1)
    ), gone as (
        delete from audit_logs d using doomed where d.id = doomed.id returning 1
    )
    select count(*) into v_count from gone;

    return v_count;
end
$$;

-- Moves tests along the calendar: scheduled to live when the window opens, live or scheduled to closed
-- when it ends. Returns what changed so the job can follow up (ranking, messages). Platform call.
-- Safe to run as often as you like: a second run finds nothing to do.
select app_drop_routine('fn_tests_sync_status');

create function fn_tests_sync_status()
returns table (test_id uuid, platform_id uuid, new_status text)
language plpgsql
as $$
#variable_conflict use_column
begin
    return query
    with closed as (
        update tests t
        set status = 'closed'
        where t.deleted_at is null
          and t.status in ('scheduled', 'live')
          and t.closes_at is not null
          and t.closes_at <= now()
        returning t.id, t.status
    ),
    opened as (
        update tests t
        set status = 'live'
        where t.deleted_at is null
          and t.status = 'scheduled'
          and t.opens_at is not null
          and t.opens_at <= now()
          and (t.closes_at is null or t.closes_at > now())
        returning t.id, t.status
    )
    select c.id, (select g.id from platform_profile g), c.status from closed c
    union all
    select o.id, (select g.id from platform_profile g), o.status from opened o;
end;
$$;

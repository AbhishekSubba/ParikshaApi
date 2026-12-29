-- Orders nobody paid within a day become "abandoned", for every institute. Run by the sweep job as the platform.
-- Returns how many changed.
select app_drop_routine('fn_payments_abandon_stale');

create function fn_payments_abandon_stale()
returns integer
language plpgsql
as $$
declare
    v_changed integer;
begin
    update payments p
    set status = 'abandoned'
    where p.status = 'created' and p.created_at < now() - interval '1 day';

    get diagnostics v_changed = row_count;
    return v_changed;
end;
$$;

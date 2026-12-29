-- Takes a Razorpay webhook event for handling. True when this call should handle it: the event id is new, or an earlier
-- attempt failed and was released (outcome "retry"). False for an event that is being handled or was handled.
select app_drop_routine('fn_razorpay_events_claim');

create function fn_razorpay_events_claim(p_tenant_id uuid, p_event_id text, p_event text)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
declare
    v_claimed integer;
begin
    insert into razorpay_events as e (tenant_id, event_id, event)
    values (p_tenant_id, p_event_id, p_event)
    on conflict (tenant_id, event_id) do update set outcome = 'received', received_at = now()
    where e.outcome = 'retry';

    get diagnostics v_claimed = row_count;
    return v_claimed > 0;
end;
$$;

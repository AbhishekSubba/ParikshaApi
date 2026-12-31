-- Lets Razorpay's next retry of an event be handled again, after handling it failed. Only an event that was claimed and
-- not finished can be released.
select app_drop_routine('fn_razorpay_events_release');

create function fn_razorpay_events_release(p_event_id text)
returns void
language sql
as $$
    update razorpay_events e set outcome = 'retry' where e.event_id = p_event_id and e.outcome = 'received'
$$;

-- Writes down what was done with a webhook event (handled, ignored, unknown_payment, failed ...).
select app_drop_routine('fn_razorpay_events_finish');

create function fn_razorpay_events_finish(p_event_id text, p_outcome text)
returns void
language sql
as $$
    update razorpay_events e set outcome = left(p_outcome, 60) where e.event_id = p_event_id
$$;

-- Marks subscriptions past their end date as expired. Platform call, run by a recurring job.
select app_drop_routine('sp_subscriptions_expire');

create procedure sp_subscriptions_expire()
language plpgsql
as $$
begin
    update series_subscriptions u
    set status = 'expired'
    where u.status = 'active'
      and u.valid_until <= now();
end;
$$;

-- Says whether the calls in this transaction are platform calls (sign-in, SuperAdmin work, background jobs).
-- Only the delete rule of audit_logs reads it (see app_is_platform in 0001_foundation.sql).
-- The API calls this first in every transaction. The setting lasts until the transaction ends, so a pooled
-- connection never carries it into the next request.
--   p_platform   'on' for a platform call, anything else for any other call
select app_drop_routine('fn_app_set_context');

create function fn_app_set_context(p_platform text)
returns void
language plpgsql
as $$
begin
    perform set_config('app.platform', case when p_platform = 'on' then 'on' else 'off' end, true);
end;
$$;

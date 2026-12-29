-- Tells PostgreSQL which institute the next calls in this transaction work for, and whether they are platform calls.
-- Row-level security reads these two settings (see app_tenant_id and app_is_platform in 0001_foundation.sql).
-- The API calls this first in every transaction. Both settings last until the transaction ends, so a pooled
-- connection never carries one institute's setting into the next request.
--   p_tenant_id  the institute id as text, or an empty text for none
--   p_platform   'on' for a platform call, anything else for an institute call
select app_drop_routine('fn_app_set_context');

create function fn_app_set_context(p_tenant_id text, p_platform text)
returns void
language plpgsql
as $$
begin
    perform set_config('app.tenant_id', coalesce(p_tenant_id, ''), true);
    perform set_config('app.platform', case when p_platform = 'on' then 'on' else 'off' end, true);
end;
$$;

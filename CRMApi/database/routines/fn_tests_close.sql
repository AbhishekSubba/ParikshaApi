-- Ends a live test now: nobody new can start it. A student who is in the middle keeps their own time.
-- Returns ok | not_found | not_live
select app_drop_routine('fn_tests_close');

create function fn_tests_close(p_tenant_id uuid, p_user_id uuid, p_id uuid, p_now timestamptz)
returns text
language plpgsql
as $$
declare
    t record;
begin
    select * into t from tests where id = p_id and tenant_id = p_tenant_id and deleted_at is null for update;
    if not found then
        return 'not_found';
    end if;
    if fn_test_effective_status(t.status, t.opens_at, t.closes_at) <> 'live' then
        return 'not_live';
    end if;

    update tests
    set status = 'closed',
        closes_at = greatest(p_now, t.opens_at + interval '1 second'),
        updated_by = p_user_id
    where id = p_id;

    return 'ok';
end;
$$;

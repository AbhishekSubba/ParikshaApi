-- Makes an approved test live, now or at a time to come. It takes times and nothing else, so what goes live is what was approved.
-- p_closes_at null leaves the test open for good, which is what previous-year papers and self-study need.
-- A test that is scheduled but not open yet can be given new times the same way.
-- Returns ok | not_found | not_approved | open (it is live or finished already)
select app_drop_routine('fn_tests_publish');

create function fn_tests_publish(p_tenant_id uuid, p_user_id uuid, p_id uuid, p_opens_at timestamptz, p_closes_at timestamptz, p_now timestamptz)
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
    if fn_test_is_open(p_id) then
        return 'open';
    end if;
    if t.review_status <> 'approved' then
        return 'not_approved';
    end if;

    update tests
    set status = case when p_opens_at <= p_now then 'live' else 'scheduled' end,
        opens_at = p_opens_at,
        closes_at = p_closes_at,
        published_at = coalesce(t.published_at, p_now),
        updated_by = p_user_id
    where id = p_id;

    return 'ok';
end;
$$;

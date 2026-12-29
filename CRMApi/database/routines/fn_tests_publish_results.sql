-- Releases the results of a test that has finished (tests.results_policy = 'manual' waits for this). Releasing a test
-- twice keeps the first time. code: ok, not_found or not_finished (the test is still open or has not opened).
select app_drop_routine('fn_tests_publish_results');

create function fn_tests_publish_results(p_tenant_id uuid, p_test_id uuid, p_now timestamptz)
returns text
language plpgsql
as $$
#variable_conflict use_column
declare
    v_status text;
begin
    select fn_test_effective_status(t.status, t.opens_at, t.closes_at)
    into v_status
    from tests t
    where t.id = p_test_id and t.tenant_id = p_tenant_id and t.deleted_at is null
    for update;

    if not found then
        return 'not_found';
    end if;

    if v_status not in ('closed', 'archived') then
        return 'not_finished';
    end if;

    update tests set results_published_at = coalesce(results_published_at, p_now) where id = p_test_id;
    return 'ok';
end;
$$;
